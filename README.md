# Agentic Lab

Agentic Lab was created to **demystify agentic AI and show how it works**.
It brings together two complementary parts:

1. **[Learn how agentic AI works](#1-learn-how-agentic-ai-works).** Guided lessons and simple
   explanations introduce agents, models, tools and context.
2. **[See it happen in Live Flow](#2-see-it-happen-in-live-flow).** Run an agent and watch the steps
   between your question and its answer: what the model receives, which tools it asks to use,
   and what comes back.

The Web front page at `/` offers **Live flow** and **Agent guide** as equal starting points.
Open the workspace directly at `/flow` or the guide at `/learn`. The product mark returns Home.

> [!WARNING]
> This is an educational sample, not a production-ready agent platform. Use a trusted local
> development environment. Before shared or public deployment, add authentication, authorization,
> sandboxing, network/tool policy, resource limits, and a reviewed data-retention policy.
> Read [SECURITY.md](SECURITY.md) before using real credentials or workspace data.

## Project Status

Agentic Lab is actively evolving. APIs, UI details, and configuration may change between versions.
Security fixes target the latest `main` branch; older releases have no separate support commitment.

## 1. Learn How Agentic AI Works

The **Learn** experience explains the building blocks of an agent through guided lessons on models,
tools and context. Start with the core idea:

**Agent = Harness + Model.** The model chooses the next step. The harness is the code around
it that supplies context, manages tools and controls execution.

1. You ask a question.
2. The harness sends the model your question, instructions, context and available tools.
3. The model returns an answer or asks to use a tool.
4. The harness checks and runs allowed tool calls, then sends the results back to the model.

This loop continues until the model gives a final answer. A request to use a tool is not permission
to run it: the harness decides what is allowed.

Explore the guided lessons at `/learn` with the [learning-only setup](#learning-only); no model
credentials or live model calls are needed.

[![The agent-loop lesson showing context, model decisions, host tool execution, observations, and final answers.](docs/images/06-guided-learning.png)](docs/images/06-guided-learning.png)

The agent loop in the guided Learn experience. [Learning guide](docs/learning.md).

## 2. See It Happen in Live Flow

**Live Flow** at `/flow` is the hands-on workspace where you run an agent and see what is happening as it runs.

- Watch the flow between the harness, model and tools as your question is processed.
- Inspect the actual model requests, responses, tool calls and results.
- Pause, step through execution and replay a captured run without running it again.

The captured activity shows what the application sends and receives, not the model's private
reasoning. Illustrations of model internals are labelled simulations.

Built with [.NET 10](https://dotnet.microsoft.com/download/dotnet/10.0),
[Aspire](https://aspire.dev/) and your choice of Azure OpenAI, OpenAI or Gemini. Read the [vision](VISION.md) for more on the project's
purpose and direction.

[![Completed Wikipedia-and-calculator conversation beside the user, harness, tools, and model diagram.](docs/images/01-live-workspace.png)](docs/images/01-live-workspace.png)

Follow a conversation alongside its agent and tools. [Workspace guide](docs/web-flow-page.md).

Screenshots captured locally on 2026-09-22 from a running Blazor build. The live run uses public
Wikipedia data and real calculator calls. Gray masks cover deployment identifiers. The
ChatGPT-labelled host is a representative demo backed by Azure OpenAI, not a connection to the
ChatGPT product. Select an image to open it at full size.

## Security, Data, and Costs

AiService, the React BFF, and the sample MCP/A2A services do not provide caller authentication or
per-user authorization. Chat endpoints can invoke tools; control and workspace endpoints also need
protection. The terminal allowlist (only `whoami` and the OS's date/time command) and workspace
working directory are **not a sandbox**: processes
run with the service account's permissions and can access files and networks outside that directory.
Use only trusted workspaces and integrations. See the [security policy](SECURITY.md) for the full
trust boundaries and private vulnerability-reporting channel.

- Live runs send prompts, conversation history, enabled instructions, selected context, and tool
   results to the configured model service. Provider charges may apply; local startup does not mean
   data stays local. Wikipedia, web-fetch, MCP, and A2A integrations can contact other services.
- Flow captures include model/tool payloads and can contain private data. Backend conversation
   history and frontend captures have separate lifetimes. Reset does not erase external copies,
   exported logs, screenshots, browser workspace preferences, or tool side effects. See
   [conversation memory](docs/agents.md), [Blazor replay retention](docs/execution-explorer.md#replay-retention),
   and [React state](docs/react-frontend.md#transport-and-state).
- OpenTelemetry collects logs, traces, and metrics for the configured collector. Review their
   contents, access, and retention before using sensitive data; aggregate metrics without content
   do not guarantee that every log or trace is free of sensitive information.

To explore without model or protocol calls, use the [learning-only Web guide](#learning-only)
without starting AppHost or the model/protocol services. Disabling an example or individual tools
does not turn live chat into an offline workflow or impose a cost limit.

## Prerequisites

For the full local application:

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).
- [Aspire CLI](https://aspire.dev/get-started/install-cli/) matching the pinned **13.5.4** version.
  The AppHost restores its Aspire SDK automatically and uses the SDK-paired CLI through `dnx`
  as a fallback when a compatible CLI is not on `PATH`.
- One model provider with a chat model that supports tool calling: an
   [Azure OpenAI](https://learn.microsoft.com/azure/ai-services/openai/) deployment (including Foundry),
   an [OpenAI API key](https://platform.openai.com/api-keys), or a
   [Gemini API key](https://aistudio.google.com/apikey).
- Git to clone the repository, or download and extract its source archive.

Docker is not required for the default local setup. The [learning-only option](#learning-only)
needs just the .NET SDK and the source code, without model credentials or Aspire orchestration.

## Run Locally

### Get the Source

```sh
git clone https://github.com/equinor/agenticlab.git
cd agenticlab
```

Run the following commands from the repository root.

### Configure a Model Provider

Choose one provider and store its settings in the AppHost's local user-secrets store. Both AiService
and A2AServer use that provider; restart the application after changing it. Keys stay in server-side
configuration, not browser settings. Never commit credentials.

#### Configure Azure OpenAI

Azure OpenAI remains the default when `Models:Provider` is absent. Existing Foundry configuration
continues to work. To select it explicitly, including when switching back from another provider:

```sh
dotnet user-secrets set "Models:Provider" "AzureOpenAI" --project src/AgenticLab.AppHost
dotnet user-secrets set "AzureOpenAI:Endpoint" "<your-azure-openai-endpoint>" --project src/AgenticLab.AppHost
dotnet user-secrets set "AzureOpenAI:ApiKey" "<your-api-key>" --project src/AgenticLab.AppHost
```

The endpoint may be the resource root (`https://<resource>.openai.azure.com/`) or the portal's
`.../openai/v1` form; the suffix is removed because the SDK adds its own path.

The default deployment (`gpt-5.6-luna`) and the selectable models are committed in
[models.json](src/AgenticLab.ModelProviders/models.json), since they are not secrets. If your resource
uses other **deployment names**, override them as described in [Choose Selectable Models](#choose-selectable-models).

#### OpenAI API

```sh
dotnet user-secrets set "Models:Provider" "OpenAI" --project src/AgenticLab.AppHost
dotnet user-secrets set "OpenAI:Model" "<your-openai-model-id>" --project src/AgenticLab.AppHost
dotnet user-secrets set "OpenAI:ApiKey" "<your-openai-api-key>" --project src/AgenticLab.AppHost
```

Use an OpenAI API key, not a ChatGPT login. API usage is
[billed separately from ChatGPT subscriptions](https://help.openai.com/en/articles/8156019-how-can-i-move-my-chatgpt-subscription-to-the-api).

#### Gemini API

```sh
dotnet user-secrets set "Models:Provider" "Gemini" --project src/AgenticLab.AppHost
dotnet user-secrets set "Gemini:Model" "<your-gemini-model-id>" --project src/AgenticLab.AppHost
dotnet user-secrets set "Gemini:ApiKey" "<your-gemini-api-key>" --project src/AgenticLab.AppHost
```

Get the key from [Google AI Studio](https://aistudio.google.com/apikey). Gemini uses Google's
[OpenAI-compatible chat API](https://ai.google.dev/gemini-api/docs/openai), including streaming and
tool calls. This compatibility API is beta; provider-specific features outside chat are not exposed.

OpenAI and Gemini need no Azure credentials or deployment. Choose a model available to your API
account that supports chat completions and function calling. Selecting a ChatGPT or Gemini **host**
in the UI only changes the example prompt; it does not select this backend or require its matching
example to be enabled.

Environment variables work too: use `Models__Provider`, `OpenAI__ApiKey` / `OpenAI__Model`, or
`Gemini__ApiKey` / `Gemini__Model`. Aspire explicitly forwards only the selected connection settings
to the inference services. Live requests send context to that provider and may incur its charges.
See [model configuration](docs/agents.md#model-providers) for model overrides and validation rules.

#### Choose Selectable Models

Users can pick the model behind a conversation in the **Model** selector to compare answers, speed and
tool calls. For Azure OpenAI the list ships in [models.json](src/AgenticLab.ModelProviders/models.json):
`gpt-5.6-luna` (default), `gpt-5.6-terra`, `gpt-5.6-sol` and `gpt-4o`. No setup is needed when your
resource has those deployments.

To use other deployments, override the default and the comma-separated list. Display names are derived
from ids (`gpt-5.6-luna` shows as "GPT-5.6 Luna"); add `=Name` to choose your own:

```sh
dotnet user-secrets set "AzureOpenAI:Deployment" "my-gpt-4o" --project src/AgenticLab.AppHost
dotnet user-secrets set "AzureOpenAI:Choices" "my-gpt-4o=GPT-4o, my-gpt-4o-mini" --project src/AgenticLab.AppHost
```

The default is always selectable, even when not listed. OpenAI and Gemini ship no list, so only their
`Model` is offered unless you set `OpenAI:Choices` or `Gemini:Choices`. The service rejects any other
model. In Docker or Radix use `AzureOpenAI__Choices` and `AzureOpenAI__Deployment` (or `OpenAI__Choices` /
`Gemini__Choices`) on both `aiservice` and `a2aserver`; Compose passes them through when exported. See
[selectable models](docs/agents.md#selectable-models) for how the selection
interacts with per-agent models and telemetry.

### Build and Start

Using the .NET CLI:

```sh
dotnet build AgenticLab.slnx
dotnet run --project src/AgenticLab.AppHost
```

Alternatively, use the Aspire CLI from the repository root:

```sh
aspire run
```

Aspire finds the AppHost through [aspire.config.json](aspire.config.json), restores and builds
it and its dependencies, then starts the application. No separate build command is needed to run it.

Open the Aspire dashboard URL printed in the terminal, then open the **web** resource's endpoint.
The dashboard also provides service logs and traces.

Development startup enables **Default**, **ChatGPT**, **GitHub Copilot** and **Copilot 365**.
Start with a conversation in Default, or select **ChatGPT / chat** and try:

> Find the height of the Eiffel Tower on Wikipedia, then calculate how much taller it is
> than a 250-metre building.

Watch the model and tool activity, inspect the captured data, or use Manual mode to advance one
step at a time. The vendor-labelled experiences are representative demos backed by your configured
model API, not connections to those vendors' consumer products.

For a coding example, use [sample-workspace](sample-workspace/README.md) with the **GitHub Copilot**
host and **Coder**. Its short guide shows how to select the folder in Settings and try its sample content.

### Run With Docker

[docker-compose.yml](docker-compose.yml) builds the four service targets in [Dockerfile](Dockerfile).
Set the selected provider's environment variables in the same terminal as Compose; AppHost
user-secrets are not loaded into containers. For example, in PowerShell:

```powershell
$env:Models__Provider = "AzureOpenAI"
$env:AzureOpenAI__Endpoint = "https://<resource>.openai.azure.com/"
$env:AzureOpenAI__ApiKey = Read-Host "Azure OpenAI API key" -MaskInput
docker compose up --build -d
```

For OpenAI or Gemini, use the matching provider and environment variables described above.
Enter keys locally, never in chat or committed files. Inference services require valid provider
configuration; this full-stack command is not a credential-free learning mode.

Open <http://localhost:8080>. Published ports are bound to localhost: Web 8080, MCP 8081,
A2A 8082 and AiService 8083. Internal service discovery uses HTTP port 8080 through
`services__aiservice__http__0`, `services__mcpserver__http__0` and `services__a2aserver__http__0`;
`ASPNETCORE_HTTP_PORTS` alone does not configure outgoing connections. Compose uses Production
settings (Default host only), without the Aspire dashboard.

After changing only Compose settings, run `docker compose up -d` from the credential-configured
terminal; rebuilding is unnecessary. Check `docker compose ps -a` and `docker compose logs --tail 100`.
Startup ordering is not readiness: if protocol discovery runs before a server is listening, the next
chat with an agent that needs it retries discovery first, at most once a minute (Discovery also
retries on demand).
Stop with `docker compose down`.

Web's data-protection keys are not persisted across container replacement. Clear this site's
cookies or use a private window if an old antiforgery cookie cannot be decrypted. This warning is
separate from service connection errors; the local sample does not disable antiforgery protection.

### Deploy to Radix

[radixconfig.yaml](radixconfig.yaml) deploys the four services to Equinor's Radix platform as the
`agenticlab` application. Radix cannot select a stage of the multi-target root Dockerfile, so each
component builds its own single-service file under [docker/](docker); keep them in sync with the
root Dockerfile's stages.

- **dev** builds and deploys on every push to `main`. **prod** is never built; promote a dev
  deployment to it from the Radix web console.
- Only `web` is public, behind the Radix OAuth2 proxy restricted to the Equinor Entra ID tenant.
  `aiservice`, `mcpserver` and `a2aserver` are internal and reach each other at
  `http://<component>:8080`.
- Prod's address is <https://agenticlab.radix.equinor.com>; dev is
  <https://agenticlab-dev.radix.equinor.com>. The existing prod app alias
  <https://agenticlab.app.radix.equinor.com> and generated component addresses remain available.
  Aliases must be available in the Radix cluster and take effect when the corresponding environment
  is deployed with this configuration.
- Dev uses the `agenticlab-web-dev` Entra ID app registration
  (`75b9ff42-b090-4385-af70-82dcbfafac0b`); prod keeps
  `742062d5-ef31-475a-84b1-282b21343b7f`. Register
  `https://agenticlab-dev.radix.equinor.com/oauth2/callback` as a **Web** redirect URI on the dev
  registration and `https://agenticlab.radix.equinor.com/oauth2/callback` on the prod registration.
  Every other address users sign in through also needs its `/oauth2/callback` URL registered on
  the corresponding environment's registration.
- `aiservice` runs with `Workspace__Mode=ReadOnlySample`: Ask, Plan and the Guide agent work on the
  bundled `sample-workspace` with read-only tools. Users can't choose server folders, write files,
  run commands or fetch web pages. See [read-only sample mode](docs/workspace.md#read-only-sample-mode).
- `aiservice` limits chat messages and answers to 500 characters (`Chat__MaxMessageLength`); every
  page shows a banner that only Open information may be entered. See [input limits](docs/agents.md#input-limits).
- `aiservice` and `web` set `Examples__copilot365__Enabled=true`, adding the Copilot 365 app next to
  Default. Its Microsoft 365 data and tools are simulated. See the
  [Copilot 365 example](src/AgenticLab.Examples.Copilot365/README.md).
- `aiservice` and `web` also set `Examples__security__Enabled=true`, adding the Security Lab host. Its
  agents replay scripted attack scenarios over an offline model and in-memory fakes, so they use no
  Azure OpenAI tokens and never send mail, read files, run commands or open connections. See the
  [Security Lab](src/AgenticLab.Examples.Security/README.md).
- Both environments configure the OAuth2 proxy with `credentials: azureWorkloadIdentity`, not a
  client secret. Each environment needs its own Entra trust on the registration listed above.
  Before promoting this change to prod, pre-create that trust only if its exact values are verified.
  Radix may expose the OAuth2 identity details only after deployment; otherwise plan a sign-in gap
  until the trust is added. Merging to `main` deploys dev, not prod.
- In Radix Console, open the environment's `web` component and the **Azure** link beside
  **OAuth2 identity enabled for Azure**. In the corresponding Entra registration, open
  **Certificates & secrets / Federated credentials / Add credential**, choose **Other issuer**,
  and copy the exact issuer, subject and audience from Radix's OAuth2 identity details. These are
  not the regular component identity details or the Microsoft login issuer in the configuration.
  Create one credential per current cluster issuer; `rx get cluster-config --context platform`
  lists those issuers. Do not infer the production subject from dev. Missing trust prevents fresh
  sign-in; the Web redirect URIs above are still required.
- After deployment, run
  `rx validate workload-identity --application agenticlab --context platform --exclude-obsolete --output json`
  and inspect `missingFederatedCredentials`, not just the exit code. The validator only discovers
  deployed identities: a passing dev result does not verify prod before its switch. Test a fresh
  sign-in through each supported address before removing any obsolete client secret, and first
  confirm that no other consumers use it. See [Radix OAuth2 workload identity](https://www.radix.equinor.com/guides/authentication/#authentication-with-azure-workload-identity).
- Both environments still require the `AzureOpenAI__Endpoint` and `AzureOpenAI__ApiKey`
  secrets of `aiservice` and `a2aserver`; OAuth2 federation does not replace these or Radix's cookie secret.
- `aiservice` and `a2aserver` set `monitoring: true` and `Metrics__PrometheusEndpoint=true`, so Radix
  Prometheus scrapes their `/metrics` endpoints and the metrics appear in Radix Grafana next to CPU
  and memory. `aiservice` exports all of the following; `a2aserver` exports token usage and requests:
  - `agenticlab_chat_messages_total` by `agent` and `host`
  - `gen_ai_client_token_usage` by model and token type (input/output); sum both services for the
    total, as the A2A specialists' tokens are only counted in `a2aserver`
  - `conversations_retained`, `conversations_expired`, `flow_active_sessions`
  - `http_server_request_duration_seconds` by route and status code

  Grafana dashboards are visible to every Radix user, so metrics never carry user, conversation or
  message data.

### Learning Only

To explore the guided lessons without configuring a model provider, run only the Web project:

```sh
dotnet run --project src/AgenticLab.Web
```

Open the listening URL printed in the terminal and choose **Agent guide**, or visit `/learn`
directly. Both the front page and guide work without the AI service; live chat at `/flow`
requires the full setup above.

### Self-Contained Examples

Optional examples are registered as independent projects, keeping their domain code, UI, assets,
tests and documentation together. See the [example catalogue and contributor guide](docs/examples.md)
and the [Windfarm project](src/AgenticLab.Examples.Windfarm/README.md) for an end-to-end process demo,
or [Copilot 365](src/AgenticLab.Examples.Copilot365/README.md) for workplace chat, research and analysis
over synthetic Microsoft 365 data. The [Security Lab](src/AgenticLab.Examples.Security/README.md) replays
scripted, fully simulated attacks (indirect prompt injection, data exfiltration via a tool, tool poisoning)
offline, without a model provider.
Every non-default host is an opt-in example, including **ChatGPT**, **Gemini**, **GitHub Copilot**,
**Claude Code**, **Claude**, **Copilot 365**, **Security Lab** and **Windfarm**. Each owns its host-specific prompts,
branding and tests. The shared learning guide remains available independently of enabled examples.
Use `Examples:<id>:Enabled=true` with IDs `chatgpt`, `gemini`, `copilot`, `claude-code`, `claude`,
`copilot365`, `security` or `windfarm`; flags can be combined. AppHost's Development settings enable `chatgpt`,
`copilot`, `copilot365` and `security`; use `--Examples:<id>:Enabled=false` to disable one. Other environments
start with only Default unless examples are explicitly enabled.

For example, enable the workplace Copilot host and its three agents:

```sh
dotnet run --project src/AgenticLab.AppHost -- --Examples:copilot365:Enabled=true
```

## Documentation

| Guide | What You Will Find |
|-------|--------------------|
| [Agents and API](docs/agents.md) | Agent personas, chat API, conversation memory, prompts, and model configuration. |
| [Web Flow Workspace](docs/web-flow-page.md) | Live visualization, panels, captured context, and execution controls. |
| [Blazor Design System](docs/design-system.md) | Shared tokens, components, local fonts, accessibility, and the development catalogue. |
| [Execution Explorer](docs/execution-explorer.md) | Replay, breakpoints, streaming/control API, and retention limits. |
| [Learning](docs/learning.md) | Guided lessons and the contextual Learn panel. |
| [Workspace Features](docs/workspace.md) | Workspace agents, skills, custom instructions, and file/terminal tools. |
| [Protocols](docs/protocols.md) | MCP tools, A2A agents, discovery, and protocol integration tests. |
| [React Frontend Example](docs/react-frontend.md) | Adding an alternative frontend on top of the existing AI service. |
| [Example Modules](docs/examples.md) | Self-contained community examples, extension contracts and registration. |
| [Architecture and Conventions](AGENTS.md) | Project structure and implementation guidance for contributors. |
| [Browser Checks](tools/README.md) | Responsive UI smoke checks and separate browser load-test setup. |
| [Security Policy](SECURITY.md) | Private vulnerability reporting, tool risks, credentials, and data boundaries. |
| [Contributing](CONTRIBUTING.md) | Development workflow, checks, pull requests, and maintainer publication gates. |

## Alternative Frontend Example (React)

Blazor is the main frontend. The optional React example shows how to add an alternative frontend
on top of the existing AI service, reusing its APIs through a backend-for-frontend. It runs alongside
Blazor and is not required for the main application.

To try it, install Node.js **24 LTS** and configure a model provider as described above, then run:

```sh
npm --prefix src/AgenticLab.React ci
aspire run -- --ReactFrontend:Enabled=true
```

Or use the .NET CLI after installing the same frontend dependencies:

```sh
dotnet run --project src/AgenticLab.AppHost -- --ReactFrontend:Enabled=true
```

Open the **react** resource's endpoint in the Aspire dashboard. The **web** resource still opens
Blazor. See the [React setup guide](docs/react-frontend.md#run-with-aspire) for customization and builds.

## Contributing

Contributions can improve code, tests, documentation, lessons, or examples. Read
[CONTRIBUTING.md](CONTRIBUTING.md) for setup, credential-free .NET tests, React/browser checks,
and pull-request expectations. Discuss substantial changes in an issue first and keep changes focused.

Never include credentials, private workspace content, or sensitive captures in issues or pull requests.
Report suspected vulnerabilities privately through the [security policy](SECURITY.md).

## License

Originally conceived and created by [o-viken](https://github.com/o-viken). Code and documentation
are licensed under the [Apache License 2.0](LICENSE), except where otherwise noted.
See [NOTICE](NOTICE) for project attribution. Third-party assets retain their own licenses,
including the [Web icons](src/AgenticLab.Web/wwwroot/icons/lucide/LICENSE) and
[React assets](src/AgenticLab.React/public/licenses/). Published container images include the
project license and attribution at `/app/LICENSE` and `/app/NOTICE`.