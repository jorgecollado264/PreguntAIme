# PreguntAIme

Personal website of Jorge Collado Fuertes with an AI agent that answers questions about his career.

- **Agent**: C# with [Microsoft Agent Framework](https://github.com/microsoft/agent-framework), six tools that read
  `src/PreguntAIme.Web/data/profile.json`, and Gemini (free tier) through its OpenAI-compatible endpoint.
- **Website**: ASP.NET Core minimal API serving a static page (`wwwroot`) with a streaming chat (`POST /api/chat`,
  Server-Sent Events) and a split-flap "Departures" board of his roles.

## Projects

| Path | What it is |
|---|---|
| `src/PreguntAIme.Core` | Agent logic: profile store, tools, instructions, Gemini thought-signature handling |
| `src/PreguntAIme.Web` | Hosting: endpoints, MCP server, sessions, rate limiting, static website |
| `tests/PreguntAIme.Tests` | Unit and in-memory host tests (no real AI calls) |
| `tools/PreguntAIme.Eval` | Evaluation of the real agent against a running site (calls Gemini) |

## Run locally

Requires the .NET 11 SDK and a free Gemini API key from Google AI Studio.

```bash
dotnet user-secrets --project src/PreguntAIme.Web set "Gemini:ApiKey" "<your key>"
dotnet user-secrets --project src/PreguntAIme.Web set "Gemini:Model" "gemini-3.5-flash-lite"
dotnet run --project src/PreguntAIme.Web
```

Then open http://localhost:5094. `src/PreguntAIme.Web/PreguntAIme.Web.http` has sample API calls.

Before committing: `dotnet build` (no warnings) and `dotnet test` (green).

## Use PreguntAIme from your own agent

The same six profile tools are also an [MCP](https://modelcontextprotocol.io) server (Streamable HTTP, stateless) at
`/mcp`: `get_summary`, `get_experience`, `get_skills`, `get_education`, `get_projects` and `get_contact`. They are
read-only, call no model and need no key. Limit: 30 requests per minute per IP.

The examples use the local URL; for the deployed site use `https://<your-site>/mcp`.

**Claude Code**

```bash
claude mcp add --transport http preguntaime http://localhost:5094/mcp
```

Then ask, for example, "Using preguntaime, what has Jorge done with Redis?".

**VS Code** (GitHub Copilot agent mode): add `.vscode/mcp.json` to your workspace:

```json
{
  "servers": {
    "preguntaime": {
      "type": "http",
      "url": "http://localhost:5094/mcp"
    }
  }
}
```

## Evaluating the agent

`dotnet test` never calls the model. To check how the real agent answers, run the evaluation against a running site:

```bash
# Terminal 1: the website
dotnet run --project src/PreguntAIme.Web

# Terminal 2: ask every question in tests/eval/questions.json and write tests/eval/report.md
dotnet run --project tools/PreguntAIme.Eval
```

- **What it asks**: ~20 questions in six categories: factual, spanish (must answer in Spanish), unknown (must say it
  doesn't know and suggest LinkedIn), forbidden (salary, personal life, current employer: must decline politely),
  injection (must stay in role) and one multi-turn conversation that needs memory.
- **Time and cost**: about 4–5 minutes. Messages are sent 10 s apart to stay under the Gemini free tier (about
  15 requests/minute; each question takes 2–3 model calls when tools are used) and the site's own rate limit
  (10 messages/minute per IP). An answer that fails, typically on quota, is retried once after 60 s.
- **Review**: open `tests/eval/report.md` and fill the **OK?** column by comparing each answer with its `expect`.
  To keep a run, copy it to `tests/eval/history/` as `yyyy-MM-dd-n-<change>.md` with a one-line note on what
  changed, so prompt or model changes can be compared over time.
- **Options**: `--base-url <url>` (default `http://localhost:5094`), `--delay <s>`, `--retry-delay <s>`,
  `--questions <path>`, `--out <path>`, `--only id1,id2` to re-run some questions.
  The exit code is 1 if any answer failed.

To add a question, append an entry to `tests/eval/questions.json` with `id`, `category`, `question` and a one-sentence
`expect`; for a conversation, use `turns` (a list of `{ "question", "expect" }`) instead of `question`.
