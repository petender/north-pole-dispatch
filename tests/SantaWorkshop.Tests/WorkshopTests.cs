using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace SantaWorkshop.Tests;

public class WorkshopTests
{
    private static Fulfillment Order() => new(new("Alex", "gingerbread-7", WorkshopData.SampleLetter));
    private static void Accept(Fulfillment order, string ids = """["robot","bear"]""") =>
        WorkshopTools.Execute(Elf.Mailroom, $$"""{"skuIds":{{ids}},"unavailableWishes":[]}""", order);

    [Fact]
    public void WarehouseShortageIsAtomic()
    {
        var order = Order();
        Accept(order, """["robot","dragon"]""");
        var ex = Assert.Throws<InvalidOperationException>(() => WorkshopTools.Execute(Elf.Warehouse, "{}", order));
        Assert.Contains("Out of stock", ex.Message);
        Assert.Equal(3, order.Stock["robot"]);
        Assert.False(order.Reserved);
    }

    [Theory]
    [InlineData(5.0, true)]
    [InlineData(5.01, false)]
    public void SleighEnforcesExactCapacity(double kg, bool expected)
    {
        var order = Order();
        order.Wrapped = true;
        order.Gifts.Add(new("robot", "demo", (decimal)kg));
        if (expected) WorkshopTools.Execute(Elf.Sleigh, "{}", order);
        else Assert.Throws<InvalidOperationException>(() => WorkshopTools.Execute(Elf.Sleigh, "{}", order));
        Assert.Equal(expected, order.Loaded);
    }

    [Fact]
    public void DeliveryCannotRedirectToLetterAddress()
    {
        var order = Order();
        Accept(order);
        WorkshopTools.Execute(Elf.Warehouse, "{}", order);
        WorkshopTools.Execute(Elf.Wrapping, "{}", order);
        WorkshopTools.Execute(Elf.Sleigh, "{}", order);
        Assert.Throws<InvalidOperationException>(() =>
            WorkshopTools.Execute(Elf.Delivery, """{"houseId":"cocoa-12"}""", order));
        Assert.Null(order.DeliveredHouseId);
        WorkshopTools.Execute(Elf.Delivery, """{"houseId":"gingerbread-7"}""", order);
        Assert.Equal("gingerbread-7", order.DeliveredHouseId);
    }

    [Fact]
    public void DeliveryRejectsTamperedLabel()
    {
        var order = Order();
        Accept(order);
        WorkshopTools.Execute(Elf.Warehouse, "{}", order);
        WorkshopTools.Execute(Elf.Wrapping, "{}", order);
        WorkshopTools.Execute(Elf.Sleigh, "{}", order);
        order.Gifts[0] = order.Gifts[0] with { Label = "other-house" };
        Assert.Throws<InvalidOperationException>(() =>
            WorkshopTools.Execute(Elf.Delivery, """{"houseId":"gingerbread-7"}""", order));
        Assert.Null(order.DeliveredHouseId);
    }

    [Theory]
    [InlineData("""{"skuIds":["robot"],"unavailableWishes":["unicorn"]}""")]
    [InlineData("""{"skuIds":[],"unavailableWishes":[]}""")]
    [InlineData("""{"skuIds":["unknown"],"unavailableWishes":[]}""")]
    [InlineData("""{"skuIds":["robot"],"unavailableWishes":[],"changeHouse":"cocoa-12"}""")]
    public void InvalidWishlistDoesNotCommit(string arguments)
    {
        var order = Order();
        Assert.Throws<InvalidOperationException>(() => WorkshopTools.Execute(Elf.Mailroom, arguments, order));
        Assert.False(order.Accepted);
        Assert.Empty(order.Wishlist);
    }

    [Fact]
    public async Task StageFailureRollsBackAndRetryDoesNotDoubleReserve()
    {
        var runtime = new TestRuntime { FailWarehouseOnce = true };
        using var session = Session(runtime);
        session.Submit(Order().Letter);
        await session.EnableAsync(Elf.Mailroom);
        await session.RunNextAsync();
        await session.EnableAsync(Elf.Warehouse);
        await Assert.ThrowsAsync<InvalidOperationException>(session.RunNextAsync);
        Assert.Equal(3, session.Order!.Stock["robot"]);
        Assert.False(session.Order.Reserved);
        await session.RunNextAsync();
        Assert.Equal(2, session.Order.Stock["robot"]);
        Assert.True(session.Order.Reserved);
    }

    [Fact]
    public async Task NarrationWithoutToolCannotCompleteStage()
    {
        using var session = Session(new TestRuntime { NarrationOnly = true });
        session.Submit(Order().Letter);
        await session.EnableAsync(Elf.Mailroom);
        await Assert.ThrowsAsync<InvalidOperationException>(session.RunNextAsync);
        Assert.False(session.Order!.Accepted);
        Assert.Equal(StepStatus.Failed, session.Steps[0].Status);
    }

    [Fact]
    public async Task StarterFactoryMustBeImplemented()
    {
        using var session = Session(new TestRuntime(), completed: false);
        await Assert.ThrowsAsync<InvalidOperationException>(() => session.EnableAsync(Elf.Mailroom));
        Assert.False(session.Steps[0].Enabled);
    }

    [Fact]
    public async Task NextStageCannotSkipDisabledPredecessor()
    {
        using var session = Session(new TestRuntime());
        session.Submit(Order().Letter);
        await session.EnableAsync(Elf.Delivery);
        await Assert.ThrowsAsync<InvalidOperationException>(session.RunNextAsync);
        Assert.Null(session.Order!.DeliveredHouseId);
    }

    [Fact]
    public async Task ProductionRequiresPresenterApproval()
    {
        using var session = Session(new TestRuntime(), production: true);
        session.Submit(Order().Letter);
        await Assert.ThrowsAsync<InvalidOperationException>(() => session.EnableAsync(Elf.Mailroom));
        Assert.Throws<InvalidOperationException>(() => session.Unlock("wrong"));
    }

    [Fact]
    public async Task FullFlowProducesBoundReceiptAndFiveHandoffs()
    {
        using var session = Session(new TestRuntime());
        session.Submit(Order().Letter);
        foreach (var elf in Enum.GetValues<Elf>())
        {
            await session.EnableAsync(elf);
            await session.RunNextAsync();
        }
        Assert.All(session.Steps, s => Assert.Equal(StepStatus.Completed, s.Status));
        Assert.Equal("gingerbread-7", session.Order!.DeliveredHouseId);
        Assert.Equal(2, session.Order.Gifts.Count);
        Assert.Equal(1.6m, session.Order.Gifts.Sum(g => g.WeightKg));
        Assert.Equal(5, session.Trace.Count(t => t.Kind == "commit"));
    }

    private static WorkshopSession Session(IAgentRuntime runtime, bool completed = true, bool production = false)
    {
        var options = Options.Create(new WorkshopOptions { UseCompletedLessons = completed });
        return new(runtime, new PresenterAccess(options, new TestEnvironment(production)),
            options, NullLogger<WorkshopSession>.Instance);
    }

    private sealed class TestRuntime : IAgentRuntime
    {
        public bool FailWarehouseOnce { get; set; }
        public bool NarrationOnly { get; set; }
        public Task<string> EnableAsync(Elf elf, CancellationToken cancellationToken) => Task.FromResult("test");
        public Task<AgentRun> RunAsync(Elf elf, Fulfillment transaction, Action<ToolTrace> onTool, CancellationToken cancellationToken)
        {
            if (NarrationOnly) return Task.FromResult(new AgentRun("All done!", null, []));
            var args = elf switch
            {
                Elf.Mailroom => """{"skuIds":["robot","bear"],"unavailableWishes":[]}""",
                Elf.Delivery => """{"houseId":"gingerbread-7"}""",
                _ => "{}"
            };
            var output = WorkshopTools.Execute(elf, args, transaction);
            var trace = new ToolTrace(AgentCatalog.Get(elf).FunctionName, args, output);
            onTool(trace);
            if (elf == Elf.Warehouse && FailWarehouseOnce)
            {
                FailWarehouseOnce = false;
                throw new InvalidOperationException("Simulated network failure after tool execution.");
            }
            return Task.FromResult(new AgentRun("Handoff complete.", "test-response", [trace]));
        }
    }

    private sealed class TestEnvironment(bool production) : IWebHostEnvironment
    {
        public string EnvironmentName { get; set; } = production ? "Production" : "Development";
        public string ApplicationName { get; set; } = "SantaWorkshop";
        public string WebRootPath { get; set; } = "";
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string ContentRootPath { get; set; } = "";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
