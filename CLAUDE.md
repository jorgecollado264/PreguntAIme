# PreguntAIme

Web personal en ASP.NET Core con un agente de IA que responde preguntas sobre mi carrera a partir de `src/PreguntAIme.Web/data/profile.json`.

## Estructura

- `src/PreguntAIme.Core` — toda la lógica (perfil, herramientas del agente, prompts). Sin dependencias de hosting.
- `src/PreguntAIme.Web` — solo hosting: minimal API, DI, configuración, ficheros estáticos.
- `tests/PreguntAIme.Tests` — tests xUnit de Core y Web (sin llamadas reales a la IA).
- `tools/PreguntAIme.Eval` + `tests/eval/questions.json` — evaluación del agente real contra la web en marcha (llama a Gemini; fuera de `dotnet test`).

## Convenciones de C#

- .NET 11 (`net11.0`), C# moderno: primary constructors, records, file-scoped namespaces, collection expressions, pattern matching.
- Nullable activado en todos los proyectos; no silenciar avisos con `!` salvo en tests.
- `Directory.Build.props` activa `TreatWarningsAsErrors`: no se aceptan warnings.

## Agente

- Cada herramienta nueva del agente lleva `[Description]` (en el método y en sus parámetros) y al menos un test en `PreguntAIme.Tests`.
- Las herramientas leen el perfil a través de `ProfileStore`; no duplicar la carga del JSON.
- Las herramientas devuelven `JsonElement`, no `string`: un string llega al modelo doblemente codificado.
- Tras cambiar instrucciones o herramientas, ejecuta la evaluación (ver README) y compara `tests/eval/report.md` con el anterior: con el modelo pequeño, arreglar un caso suele romper otro.

## Secretos y coste

- Nunca secretos en el código ni en `appsettings*.json`. En local: `dotnet user-secrets` (proyecto Web); en Azure: App Settings.
- Coste 0: modelo Gemini del tier gratuito a través de su endpoint compatible con OpenAI, y hosting en Azure App Service plan F1. No añadir servicios ni dependencias de pago.

## Antes de terminar cualquier tarea

```
dotnet build   # sin warnings
dotnet test    # todo en verde
```
