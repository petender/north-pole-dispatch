# North Pole Dispatch

**Five agents. Real C# tools. One magical (fictional) delivery.**

A holiday-themed Microsoft Foundry workshop for experienced .NET developers:
Blazor Server, Fluent UI v5, animated elf stations, presenter-controlled execution,
strict function calling, typed handoffs and an intentionally empty learner starter.

## Start here

- [Build it step by step: technical blog](docs/blog.md)
- [Every agent's instruction contract](docs/agent-instructions.md)
- [Conference run of show](docs/presenter-guide.md)
- [Empty factories to implement](src/SantaWorkshop/AgentLessons.cs)
- [Reference agents and JSON schemas](src/SantaWorkshop/AgentCatalog.cs)
- [Function execution and guardrails](src/SantaWorkshop/WorkshopTools.cs)
- [Foundry SDK integration](src/SantaWorkshop/AgentRuntime.cs)
- [azd infrastructure](infra/main.bicep)

```mermaid
flowchart LR
    Letter[Dear Santa letter] --> Pip[Pip: Mailroom]
    Pip -->|Accepted wishlist| Wren[Wren: Warehouse]
    Wren -->|Reserved SKUs| Tinsel[Tinsel: Wrapping]
    Tinsel -->|Labeled gifts| Dash[Dash: Sleigh]
    Dash -->|Loaded manifest| Santa[Santa: Delivery]
    Santa --> Receipt[Verified fictional house + receipt]
```

There are exactly **five** model-powered agents. Santa is agent five; the C#
orchestrator is not a sixth agent. This is an application-orchestrated multi-agent
pipeline using Foundry prompt agents, **not** a deployed Foundry Workflow, hosted
Agent Framework agent, autonomous A2A network, or physical delivery system.
Functions execute inside the ASP.NET server; Foundry selects function arguments.
Each specialist gets a fresh Responses request with a scoped order context.

## Requirements

.NET 10 SDK (see `global.json`), VS Code with C# Dev Kit, PowerShell 7,
Azure CLI and Azure Developer CLI. Git is needed to clone the sample.
Azure requires permission to provision resources and assign roles, plus model quota.
The template uses an App Service B1 plan: it incurs hosting charges while running.
Foundry model calls incur token charges. GlobalStandard inference can process
outside your selected resource region; consider DataZoneStandard if required.

## Rehearse without Azure

```powershell
git clone https://github.com/petender/north-pole-dispatch.git
Set-Location north-pole-dispatch
.\scripts\Start-Local.ps1 -Completed
```

Open http://localhost:5241. Post the default letter. Click **Build this elf**,
read its instructions/code, **Enable**, and **Run next elf**. Enable all five
before **Auto sleigh** to run the full chain automatically.

Simulation is explicitly labeled. Its keyword parser is intentionally limited:
use the five catalogue toys. It runs the same local domain tools, but creates
no Foundry agents and makes no model calls. Do not treat it as an evaluation of
an LLM's intent recognition or prompt-injection resistance.

Run without `-Completed` to practice implementing one empty factory at a time.

## Deploy the empty learner starter

```powershell
az login
azd auth login
azd env new santa-learning
azd env set AZURE_LOCATION centralus
azd env set AZURE_MODEL_NAME gpt-5.4-mini
azd env set AZURE_MODEL_VERSION 2026-03-17
azd env set AZURE_MODEL_CAPACITY 50
.\scripts\Initialize-Presenter.ps1
azd up
code .
```

Choose your own subscription when prompted. Confirm model/version availability
and quota for your region: defaults were live-tested in Central US on 2026-11-29.
See the blog for model discovery and alternative deployment settings.

The starter has an account, project, model deployment, managed identity, RBAC
and working baseline web app, but **zero agent resources**. All five factories
return null. Provisioning and application startup do not create agents.
The initializer is explicit because older azd versions resolve parameters before
running preprovision hooks. It generates a password in the ignored `.azure` folder.
On macOS/Linux use `sh scripts/initialize-presenter.sh` instead.

Retrieve the presenter password privately:

```powershell
azd env get-value WORKSHOP_PRESENTER_PASSWORD
```

Do not show it on the projector or commit/share `.azure`.
The deployed site requires this password to enable or invoke agents. In
Development only, an unset password unlocks the local presenter booth.
The shared password is a workshop safeguard, not enterprise authentication.

## Grow into the complete application

Implement `Mailroom` in `AgentLessons.cs` using the snippet in the code drawer,
then `azd deploy web`. Refresh the site, unlock the booth, and enable Pip.
Repeat for Warehouse, Wrapping, Sleigh and Delivery. A restart/redeploy resets
browser sessions; repost the letter and replay earlier implemented stages.
Code in the drawer is read-only: buttons execute registered C# code, never eval.

To run the complete reference demo against Azure from your workstation:

```powershell
.\scripts\Start-Local.ps1 -Foundry -Completed
```

To deploy a complete **presenter** environment instead of the starter:

```powershell
azd env set WORKSHOP_COMPLETED_LESSONS true
azd provision
azd deploy web
```

This setting exposes all five reference implementations; the agents still get
created only when explicitly enabled. Do not use the setting for learner exercises.

## Validate

```powershell
dotnet test .\tests\SantaWorkshop.Tests\SantaWorkshop.Tests.csproj
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:Workshop__UseCompletedLessons = 'true'
dotnet run --project .\src\SantaWorkshop -- --smoke
```

For a real Foundry smoke test set `Workshop__Mode=Foundry`,
`Workshop__ProjectEndpoint` to the `FOUNDRY_PROJECT_ENDPOINT` azd output,
and `Workshop__ModelDeployment` to `AZURE_MODEL_DEPLOYMENT`.
Each successful run prints five completed stages and the exact-house receipt.
Smoke tests create agent versions and consume model tokens in Foundry mode.

## Deliberate boundaries

- Order state, inventory and trace are **per browser circuit, in memory**.
  Each new letter resets demonstration stock; this is not a global warehouse.
  Orders are not durable across refresh/restart. Foundry agents and Azure resources
  are durable, but order execution is not. Production needs transactional storage.
- Every stage works on a copy and commits only after the required tool and final
  response succeed. Retrying a failed stage does not duplicate a local reservation.
  This is not a distributed transaction or an exactly-once physical delivery guarantee.
- The exact selected house is trusted UI state; the letter cannot change it.
  Content policies and instructions do not prove full prompt-injection resistance.
- All resources use synthetic names/addresses. Never enter real child information.
- 120 model requests per app-process lifetime, four turns per stage and a 90-second
  stage timeout bound the demo. SDK retries can increase physical HTTP attempts.
  This is a guardrail, **not** a billing cap; a restart or scale-out resets the counter.
- The web identity has Foundry User on this dedicated account to create agents and
  invoke its model. No keys are used. Account scope is limited to the sample account.
- The SDK packages are pinned; Responses and version-bound clients retain experimental
  diagnostics (`OPENAI001`, `AAIP002`), documented and explicitly suppressed.
- Enable caches agent versions per web-host lifetime. Re-enabling after a restart
  can create another version of the same named agent, never a sixth agent name.

## Cleanup

```powershell
azd down
```

Review the confirmation carefully; it deletes this environment's Azure resources.
Foundry may retain soft-deleted resources. Do not delete shared resource groups.
See [MIT license](LICENSE).
