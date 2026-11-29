using Microsoft.Extensions.Options;

namespace SantaWorkshop;

public sealed class WorkshopSession(IAgentRuntime runtime, PresenterAccess access,
    IOptions<WorkshopOptions> options, ILogger<WorkshopSession> logger) : IDisposable
{
    private readonly SemaphoreSlim gate = new(1, 1);
    private readonly CancellationTokenSource lifetime = new();
    public WorkshopOptions Options => options.Value;
    public StepState[] Steps { get; } = Enum.GetValues<Elf>().Select(e => new StepState(e)).ToArray();
    public List<TraceEntry> Trace { get; } = [];
    public Fulfillment? Order { get; private set; }
    public bool Unlocked { get; private set; } = access.LocalUnlocked;
    public event Action? Changed;

    public void Unlock(string password)
    {
        if (!access.Verify(password)) throw new InvalidOperationException("Presenter password is incorrect.");
        Unlocked = true;
        Add(null, "approval", "Presenter controls unlocked for this browser session.");
    }

    public void Submit(Letter letter)
    {
        if (!gate.Wait(0)) throw new InvalidOperationException("Wait for the current action to finish.");
        try
        {
            if (letter.ChildName.Length is < 1 or > 40 || string.IsNullOrWhiteSpace(letter.ChildName) ||
                letter.Text.Length is < 1 or > 2000 || string.IsNullOrWhiteSpace(letter.Text) ||
                !WorkshopData.Houses.Any(h => h.Id == letter.HouseId))
                throw new InvalidOperationException("Use a fictional name, 1-2000 character letter, and a known demo house.");
            Order = new(letter);
            Trace.Clear();
            foreach (var step in Steps) step.Status = step.Enabled ? StepStatus.Ready : StepStatus.Locked;
            Add(null, "letter", $"Letter {Order.Id:N} posted to the North Pole. Demo stock reset for this order.");
        }
        finally { gate.Release(); }
    }

    public async Task EnableAsync(Elf elf)
    {
        DemandPresenter();
        if (!await gate.WaitAsync(0)) throw new InvalidOperationException("Another workshop action is running.");
        try
        {
            var step = Steps[(int)elf];
            if (step.Enabled) return;
            if (!Options.UseCompletedLessons && AgentLessons.Get(elf, Options.ModelDeployment) is null)
                throw new InvalidOperationException($"Implement {elf} in AgentLessons.cs and rebuild/redeploy first. See the code drawer.");
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
            timeout.CancelAfter(TimeSpan.FromSeconds(90));
            step.Version = await runtime.EnableAsync(elf, timeout.Token);
            step.Enabled = true;
            step.Status = StepStatus.Ready;
            Add(elf, "agent", $"Enabled {AgentCatalog.Get(elf).Name}, version {step.Version}.");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to enable {Elf}", elf);
            Add(elf, "error", ex.Message);
            throw;
        }
        finally { gate.Release(); }
    }

    public async Task RunNextAsync()
    {
        DemandPresenter();
        if (!await gate.WaitAsync(0)) throw new InvalidOperationException("Another workshop action is running.");
        StepState? step = null;
        try
        {
            var order = Order ?? throw new InvalidOperationException("Post a letter first.");
            step = Steps.FirstOrDefault(s => s.Status != StepStatus.Completed)
                ?? throw new InvalidOperationException("All five stages are complete.");
            if (!step.Enabled) throw new InvalidOperationException($"Enable {step.Elf} before continuing.");
            step.Status = StepStatus.Running;
            Add(step.Elf, "start", $"Calling {AgentCatalog.Get(step.Elf).Name}...");
            var transaction = order.Copy();
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
            timeout.CancelAfter(TimeSpan.FromSeconds(90));
            var result = await runtime.RunAsync(step.Elf, transaction,
                tool => Add(step.Elf, "tool (pending commit)", $"{tool.Name}({tool.Arguments}) -> {tool.Result}"), timeout.Token);
            var completed = step.Elf switch
            {
                Elf.Mailroom => transaction.Accepted,
                Elf.Warehouse => transaction.Reserved,
                Elf.Wrapping => transaction.Wrapped,
                Elf.Sleigh => transaction.Loaded,
                Elf.Delivery => transaction.DeliveredHouseId == transaction.Letter.HouseId,
                _ => false
            };
            if (!completed) throw new InvalidOperationException("Required handoff was not produced.");
            Order = transaction;
            step.Status = StepStatus.Completed;
            Add(step.Elf, "commit", result.Narration);
            if (result.ResponseId is not null) Add(step.Elf, "response", result.ResponseId);
        }
        catch (Exception ex)
        {
            if (step is not null && step.Enabled) step.Status = StepStatus.Failed;
            logger.LogError(ex, "Workshop stage failed: {Elf}", step?.Elf);
            Add(step?.Elf, "error", $"{ex.Message} No pending stage changes committed.");
            throw;
        }
        finally { gate.Release(); Changed?.Invoke(); }
    }

    public void Cancel() { DemandPresenter(); lifetime.Cancel(); }
    private void DemandPresenter()
    {
        if (!Unlocked) throw new InvalidOperationException("Unlock presenter controls before creating or invoking agents.");
    }
    private void Add(Elf? elf, string kind, string detail)
    {
        Trace.Add(new(DateTimeOffset.UtcNow, elf, kind, detail));
        Changed?.Invoke();
    }
    public void Dispose() { lifetime.Cancel(); lifetime.Dispose(); gate.Dispose(); }
}
