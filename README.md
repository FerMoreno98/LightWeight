# LightWeight

Aplicación para planificar y registrar entrenamientos de fuerza / culturismo, con la vista puesta en convertirse en una plataforma completa de seguimiento físico: entrenamiento, nutrición, métricas corporales, actividad diaria (NEAT) e integración con dispositivos. Los datos también se pueden consultar desde Claude, ChatGPT u otro cliente de IA a través de un servidor MCP.

- **Backend:** .NET 10 · ASP.NET Core Minimal APIs · EF Core + PostgreSQL · FluentMigrator · FluentValidation
- **Frontend:** Angular 22 (standalone components + signals) · Tailwind CSS 4 · Bun
- **Arquitectura:** monolito modular con DDD y CQRS ligero (mediator propio)
- **IA:** servidor MCP (`ModelContextProtocol.AspNetCore`) y estimación visual del % graso con la API de Anthropic (opcional)
- **Despliegue:** Docker Compose + Caddy, con CI/CD en GitHub Actions

---

## Índice

- [Estado del proyecto](#estado-del-proyecto)
- [Arquitectura](#arquitectura)
- [Estructura del repositorio](#estructura-del-repositorio)
- [Puesta en marcha](#puesta-en-marcha)
- [Módulos](#módulos)
- [Servidor MCP](#servidor-mcp)
- [Fotos de progreso y % graso](#fotos-de-progreso-y--graso)
- [Tests](#tests)
- [CI/CD y producción](#cicd-y-producción)
- [Convenciones](#convenciones)
- [Ideas y features futuras](Doc/TODO.md)
- [Deuda técnica](Doc/TechnicalDebt.md)

---

## Estado del proyecto

| Módulo | Backend | Frontend | Descripción |
|---|:-:|:-:|---|
| **Auth** | ✅ | ✅ | Login sin contraseña por OTP al email, JWT + refresh token rotativo. Acceso de clientes MCP con tokens personales (PAT) u OAuth 2.1 con PKCE |
| **UserProfile** | ✅ | ✅ | Datos personales (nombre, sexo y fecha de nacimiento): onboarding tras el primer login y edición desde el perfil |
| **Training** | 🚧 | 🚧 | Programas, plantillas, sesiones y series; ciclos de planificación con fase (volumen / definición / mantenimiento); asistente de onboarding; programas compartidos por enlace; ubicaciones de entrenamiento; superseries y técnicas avanzadas (drop set, cluster, myo-reps, rest-pause) con miniseries; publica cada sesión terminada para el dashboard |
| **BodyMetrics** | ✅ | ✅ | Peso, perímetros, pliegues y % graso: registrar, corregir y borrar; publica eventos para el dashboard. Fotos de progreso cifradas de extremo a extremo, con comparador, y estimación visual del % graso con IA |
| **Nutrition** | ✅ | ✅ | Totales diarios (kcal y macros) del diario de FatSecret; en el dashboard, pestaña Nutrición bajo el rendimiento de sesión y peso + kcal y proteína en Evolución |
| **NEAT** | ✅ | ✅ | Actividad fuera del entrenamiento: plantillas con kcal aproximadas que se apuntan con un toque (+1) desde la home, historial corregible y kcal por semana en Evolución |
| **DeviceIntegration** | 🚧 | 🚧 | FatSecret hecho: conectar la cuenta (OAuth 1.0) desde el perfil, importar el historial y pasada nocturna a las 03:30; faltan básculas y wearables (AmazFit) |
| **Dashboard** | 🚧 | 🚧 | Read model para gráficas a partir de eventos: evolución de medidas y % graso por fuente (pestaña "Evolución"); carga, RPE, recuperación y volumen en la home; y "Progreso" por ejercicio (estado de fuerza, 1RM estimado, fatiga entre series por zona) con filtros por macrociclo actual y ubicación. Falta elegir macrociclos pasados |
| **MCP** | ✅ | ✅ | Servidor MCP en `/api/mcp`, de consulta y para planificar plantillas; los tokens y las apps conectadas se gestionan desde el perfil |

✅ funcional · 🚧 en desarrollo · 🧩 esqueleto de proyectos · 📝 solo diseño (`.md`)

---

## Arquitectura

### Monolito modular

Una única aplicación (`LightWeight.App`) aloja todos los módulos. Cada módulo es independiente, tiene su propio esquema en PostgreSQL y se comunica con los demás **solo mediante eventos de integración** (contratos en `shared/Contracts`), nunca accediendo a las tablas o clases de otro módulo.

Cada módulo sigue la misma estructura en capas:

```
LightWeight.<Modulo>.Domain          Agregados, entidades, value objects, eventos de dominio, interfaces de repositorio
LightWeight.<Modulo>.Application     Commands / Queries + handlers, validadores, excepciones de aplicación
LightWeight.<Modulo>.Infrastructure  EF Core (DbContext, configuraciones), repositorios, migraciones FluentMigrator
LightWeight.<Modulo>.Api             Endpoints Minimal API y DTOs
testing/LightWeight.<Modulo>.UnitTests
```

Dependencias: `Api → Application → Domain`, `Infrastructure → Domain`. El dominio no conoce a nadie.

### Shared kernel (`backend/LighWeight/src/shared`)

| Carpeta | Contenido |
|---|---|
| `BuildingBlocks` | `Entity`, `AggregateRoot`, `ValueObject`, `DomainEvent`, utilidades de persistencia |
| `Mediator` | Mediator propio: `ICommand`, `IQuery`, sus handlers e `IMediator` (`SendAsync` / `QueryAsync`) |
| `Behavior` | Pipeline behaviors; `ValidationPipelineBehavior` ejecuta los validadores de FluentValidation antes de cada handler |
| `Messaging` | Despacho de eventos de dominio y publicación de eventos de integración entre módulos |
| `Contracts` | Eventos de integración públicos (p. ej. `UserCreatedIntegrationEvent`) |
| `Migrations` | `MigrationOrchestrator`: ejecuta las migraciones de cada módulo al arrancar |
| `Types` | `IClock` / `SystemClock` para poder controlar el tiempo en tests |

### Arranque de la API

`LightWeight.App/Program.cs` registra los módulos (`Add<Modulo>Module`) y el servidor MCP (`AddLightWeightMcp`), configura CORS, rate limiting y los tres esquemas de autenticación (JWT de la web, PAT y OAuth para MCP) y, al arrancar:

1. Ejecuta las migraciones de todos los módulos (`RunModuleMigrationsAsync`).
2. Carga los datos iniciales del módulo Training, como el catálogo de ejercicios (`SeedTrainingDataAsync`).
3. Mapea los endpoints de cada módulo y `/api/mcp`.

### Frontend (`frontend/LightWeight/src/app`)

Organizado por módulos, igual que el backend:

```
Core/Auth            Interceptor HTTP (añade el Bearer y refresca el token ante un 401) y almacenamiento del token
Shared/navbar        Barra de navegación
Modules/<Modulo>/
  data/              Servicio de API (HttpClient) y tipos
  state/             Store basado en signals (isLoading, error, datos)
  UI/                Componentes standalone por pantalla
  <Modulo>.Routes.ts Rutas cargadas de forma lazy
```

---

## Estructura del repositorio

```
.
├── backend/LighWeight/
│   ├── src/
│   │   ├── App/LightWeight.App/   Host de la API (Program.cs, appsettings, extensiones de arranque)
│   │   ├── App/LightWeight.Mcp/   Servidor MCP: tools y prompts que consultan los módulos por IMediator
│   │   ├── Modules/               Un directorio por módulo (auth, training, user-profile, ...)
│   │   └── shared/                Shared kernel
│   └── Dockerfile
├── frontend/LightWeight/          Aplicación Angular (+ Dockerfile y nginx.conf)
├── Doc/                           Diagramas, plan de fotos, ideas futuras y deuda técnica
├── deploy/                        Caddyfile, script de despliegue y copias de seguridad (producción)
├── .github/workflows/             CI (tests) y CD (imágenes y despliegue)
├── docker-compose.yaml            API + PostgreSQL + Mailpit + frontend (solo desarrollo)
├── docker-compose.prod.yaml       Producción: Caddy + API + frontend + PostgreSQL
└── .env.example                   Variables que necesita docker compose (copiar a .env)
```

---

## Puesta en marcha

### Requisitos

- [.NET SDK 10](https://dotnet.microsoft.com/download)
- [Bun](https://bun.sh) 1.4+ (gestor de paquetes del frontend)
- [Node.js](https://nodejs.org) 24.15+ (ejecuta Angular CLI)
- [Docker](https://www.docker.com/) (para PostgreSQL y Mailpit, o para levantarlo todo)

La API siempre queda en `http://localhost:5196/api`, tanto con Docker como con `dotnet run`, que es la URL que usa el frontend (`frontend/LightWeight/src/Environments/Environment.ts`). No hace falta cambiar nada en Angular según cómo arranques la API.

### Opción A — Todo con Docker

```bash
cp .env.example .env      # y rellena JWT_SECRET (p. ej. con: openssl rand -base64 48)
docker compose up --build
```

| Servicio | URL |
|---|---|
| Frontend | http://localhost:4200 |
| API | http://localhost:5196/api |
| Mailpit (bandeja de los OTP) | http://localhost:8025 |
| PostgreSQL | `localhost:5432` · BD `lightweight` |

> `docker-compose.yaml` está pensado **solo para desarrollo local**: usa credenciales de PostgreSQL por defecto, `ASPNETCORE_ENVIRONMENT=Development` y expone la base de datos y Mailpit en tu máquina. No lo uses tal cual en un servidor.

### Opción B — Desarrollo local

**1. Infraestructura** (PostgreSQL y Mailpit)

```bash
docker compose up -d db mailpit
```

**2. Configuración del backend**

Crea `backend/LighWeight/src/App/LightWeight.App/appsettings.Development.json`. Está en `.gitignore` y en `.dockerignore`, así que no se sube a git ni se copia a la imagen Docker:

```json
{
  "Cors":   { "AllowedOrigins": ["http://localhost:4200"] },
  "Smtp":   { "Host": "localhost", "Port": 1025 },
  "Jwt": {
    "Secret": "<cadena aleatoria de al menos 32 caracteres; genera la tuya, no reutilices ejemplos>",
    "Issuer": "LightWeight.Api",
    "Audience": "LightWeight",
    "AccessTokenExpirationMinutes": 15
  },
  "Auth":  { "RefreshCookie": { "Secure": false } },
  "OAuth": { "PublicBaseUrl": "http://localhost:5196", "FrontendBaseUrl": "http://localhost:4200" },
  "ConnectionStrings": {
    "defaultConnection": "Host=localhost;Port=5432;Username=<usuario>;Password=<contraseña>;Database=lightweight"
  }
}
```

**3. API**

```bash
cd backend/LighWeight/src/App/LightWeight.App
dotnet run --launch-profile http        # http://localhost:5196
```

Las migraciones se aplican solas al arrancar.

**4. Frontend**

```bash
cd frontend/LightWeight
bun install
bun run start                           # http://localhost:4200
```

**5. Primer login**

El login es sin contraseña: escribe cualquier email en http://localhost:4200 y recoge el código en Mailpit (http://localhost:8025). El usuario se crea automáticamente la primera vez.

### Integraciones opcionales

Sin sus claves la aplicación arranca igual y la función queda desactivada. Con Docker van en `.env` (ver `.env.example`); con `dotnet run`, en `appsettings.Development.json`:

| Integración | Variables en `.env` | Sección en `appsettings` |
|---|---|---|
| FatSecret (diario de alimentación) | `FATSECRET_CONSUMER_KEY`, `FATSECRET_CONSUMER_SECRET`, `FATSECRET_TOKEN_ENCRYPTION_KEY` | `FatSecret` (`ConsumerKey`, `ConsumerSecret`, `TokenEncryptionKey`, `CallbackUrl`) |
| Estimación de % graso con IA (Anthropic) | `BODYFAT_AI_API_KEY`; opcionales: `BODYFAT_AI_MODEL`, `BODYFAT_AI_MONTHLY_USER_QUOTA`, `BODYFAT_AI_MONTHLY_GLOBAL_QUOTA` | `BodyFatAi` (`ApiKey`, `Model`, `MonthlyUserQuota`, `MonthlyGlobalQuota`) |

Las fotos cifradas se guardan en disco, en `PhotoStorage:RootPath` (con Docker, el volumen `api-photos`).

### Secretos y configuración

- Ningún secreto se versiona. Los valores sensibles van en `appsettings.Development.json` (con `dotnet run`) o en `.env` (con Docker). Los dos están en `.gitignore`, y `appsettings.Development.json` también está excluido de la imagen Docker.
- Las credenciales de PostgreSQL de `docker-compose.yaml` son solo para el contenedor local; úsalas en `<usuario>` y `<contraseña>` si trabajas contra él. Si usas otra base de datos (por ejemplo en la nube), su cadena de conexión debe ir solo en tu `appsettings.Development.json`.
- Si un secreto llega a subirse por error, no basta con borrarlo en un commit nuevo: hay que **rotarlo** (cambiar la contraseña o la clave), porque sigue en el historial.

---

## Módulos

Cada módulo documenta su modelo de dominio, eventos, endpoints y reglas de negocio en su propia carpeta:

| Módulo | Documentación |
|---|---|
| Auth | [`Modules/auth`](backend/LighWeight/src/Modules/auth) |
| UserProfile | [`Modules/user-profile`](backend/LighWeight/src/Modules/user-profile) |
| Training | [`Modules/training`](backend/LighWeight/src/Modules/training) · [diagrama](Doc/TrainingModuleDiagram.drawio) |
| BodyMetrics | [`Modules/bodymetrics`](backend/LighWeight/src/Modules/bodymetrics) |
| Nutrition | [`Modules/nutrition`](backend/LighWeight/src/Modules/nutrition) |
| NEAT | [`Modules/neat`](backend/LighWeight/src/Modules/neat) |
| DeviceIntegration | [`Modules/deviceintegration`](backend/LighWeight/src/Modules/deviceintegration) |
| Dashboard | [`Modules/dashboard`](backend/LighWeight/src/Modules/dashboard) |

En cada carpeta:

- `<Modulo>.md`: descripción funcional (responsabilidad, agregados, eventos, endpoints).
- `AGENTS.md`: invariantes y reglas no evidentes (también sirve de contexto para asistentes de IA). Lo tienen auth, user-profile, training, bodymetrics, neat y dashboard. Las reglas generales del proyecto están en el [`AGENTS.md`](AGENTS.md) de la raíz.

Los endpoints de cada módulo cuelgan de `/api/<modulo>` y se definen en `LightWeight.<Modulo>.Api/<Modulo>Module.cs`. Salvo los de login, refresco de sesión y el protocolo OAuth, todos requieren `Authorization: Bearer <token>`, y el `UserId` se obtiene siempre del token. Puedes probarlos con `backend/LighWeight/src/App/LightWeight.App/LightWeight.App.http`.

---

## Servidor MCP

`LightWeight.Mcp` expone los datos del usuario a clientes de IA (Claude, ChatGPT, Claude Code, MCP Inspector...) en `/api/mcp`, con Streamable HTTP y sin estado. Por defecto es de solo lectura; con permiso del usuario también puede crear programas, y crear, editar y borrar plantillas, nunca tocar lo ya entrenado. El usuario sale siempre del token, nunca de un parámetro.

| Tool | Qué devuelve |
|---|---|
| `get_overview` | Resumen reciente: ciclo activo, peso, % graso, nutrición, carga y ejercicios destacados. Es el punto de partida |
| `get_training_cycles` | Macrociclos con sus mesociclos, fase, lesiones y comentarios |
| `get_training_program` | Programa actual, con sus plantillas, sesiones y series planificadas por músculo |
| `get_template_detail` | Detalle de una plantilla planificada |
| `search_exercises` | Ejercicios del catálogo por nombre y grupo muscular |
| `preview_training_template` | Comprueba una plantilla completa y calcula su volumen por músculo, sin guardar nada |
| `create_training_template` | Crea una plantilla completa en un programa. Necesita `training:write` |
| `update_training_template` | Edita una plantilla: añade, cambia, quita y reordena series y sesiones, todo o nada. Necesita `training:write` |
| `delete_training_template` | Borra una plantilla. Si es la de la semana en curso, avisa y pide confirmarlo. Necesita `training:write` |
| `create_program` | Crea un programa vacío. Necesita `training:write` |
| `get_volume_landmarks` | Landmarks de volumen de Israetel por músculo (series directas por semana), orientativos y para intermedios o avanzados |
| `get_training_load` | Sesiones con carga, RPE, bienestar y nutrición, y volumen semanal por músculo |
| `get_strength_progress` | Ejercicios con 1RM estimado y tendencia |
| `get_exercise_detail` | Progresión, fatiga y últimas sesiones de un ejercicio |
| `get_body_composition` | Peso semanal, perímetros, pliegues y % graso |
| `get_nutrition_history` | Medias semanales de calorías y proteína, y actividad semanal fuera del entrenamiento |

**Cómo se cuenta el volumen:** para no complicarlo, cada serie suma 1 a todos los músculos que tiene marcados, sean primarios o secundarios (un press marcado con pecho y tríceps suma 1 a cada uno). Los landmarks publicados suelen contar solo las series directas, así que estos totales no se comparan con ellos tal cual; las descripciones de las tools se lo avisan a la IA.

También ofrece tres prompts opcionales: `analyze_plateau` (estancamiento en un ejercicio), `review_phase_progress` (progreso en la fase actual) y `create_template_variant` (diseñar una plantilla a partir de otra).

Hay dos formas de conectarse. Las dos dan solo lectura (`mcp:read`); el permiso para editar programas y plantillas (`training:write`) va aparte y desactivado por defecto. Sin él, las tools que crean, editan o borran devuelven un error que explica cómo activarlo:

- **OAuth 2.1** (Claude.ai, ChatGPT...): añade `https://<dominio>/api/mcp` como conector y acepta la pantalla de consentimiento. El cliente se registra solo.
- **Token personal (PAT)**: créalo en el perfil y envíalo como `Authorization: Bearer lw_pat_...`. Por ejemplo, en Claude Code:

```bash
claude mcp add --transport http lightweight http://localhost:5196/api/mcp --header "Authorization: Bearer <token>"
```

Los tokens y las apps conectadas se revocan desde el perfil. El límite es de 120 peticiones por minuto e IP.

---

## Fotos de progreso y % graso

- **Fotos cifradas de extremo a extremo.** El navegador las cifra con una contraseña de fotos distinta del login. El servidor solo guarda datos cifrados y metadatos (fecha, pose y tamaño). **No hay recuperación:** si se olvida la contraseña, solo se pueden borrar las fotos y empezar de nuevo. Diseño completo en [`Doc/ProgressPhotos.md`](Doc/ProgressPhotos.md).
- **% graso con su fuente.** Se puede registrar a mano, por bioimpedancia, DEXA o estimación con IA. El dashboard añade el calculado con los pliegues (Yuhasz) y dibuja cada fuente por separado.
- **Estimación con IA.** Es opcional y pide consentimiento cada vez. Es la única excepción al cifrado: el navegador envía una copia descifrada y reducida de las fotos elegidas, que pasa por la API hasta Anthropic. LightWeight no la guarda ni la registra en los logs. Por defecto hay 2 estimaciones al mes por usuario y 200 en total.

---

## Tests

Tests unitarios con **xUnit**, **NSubstitute** y **FluentAssertions**, uno por módulo en `Modules/<modulo>/testing/`:

```bash
# Un módulo concreto
dotnet test backend/LighWeight/src/Modules/training/testing/LightWeight.Training.UnitTests

# Todos los módulos
for p in backend/LighWeight/src/Modules/*/testing/*/; do dotnet test "$p"; done
```

Frontend (Vitest):

```bash
cd frontend/LightWeight && bun run test
```

---

## CI/CD y producción

- **CI** (`ci.yml`): en cada push a `main` y en cada PR compila la API y ejecuta los tests de backend y frontend, además del build de producción de Angular.
- **CD** (`cd.yml`): cuando CI pasa en `main`, publica las imágenes en `ghcr.io` y despliega por SSH con `deploy/deploy.sh`. Para volver a una versión anterior se lanza a mano con el SHA del commit.
- **Producción** (`docker-compose.prod.yaml`): solo Caddy es accesible desde internet. Gestiona HTTPS, las cabeceras de seguridad (CSP incluida) y el proxy a la API y a la web. Las variables necesarias están en `.env.example`.
- **Copias de seguridad:** `deploy/backup.sh` hace una copia diaria cifrada y la sube fuera del servidor.

---

## Convenciones

- **Commits:** [Conventional Commits](https://www.conventionalcommits.org/) con el módulo como scope, p. ej. `feat(training): ...`, `fix(auth): ...`, `refactor(training): ...`.
- **Base de datos:** un esquema por módulo (`auth`, `userprofile`, `training`, ...) y tablas con prefijo del módulo (`training_Programs`). Las migraciones son **FluentMigrator**, con versión `yyyyMMddHHmm`. No modifiques una migración ya aplicada: crea una nueva.
- **Enums:** se guardan como texto en la base de datos.
- **Casos de uso:** un comando o consulta por carpeta (`Commands/<Agregado>/<Accion>/`) con su `Command`, su `Handler` y su `Validator`, registrados en el `DependencyInjection.cs` del módulo.
- **Errores:** `GlobalExceptionHandler` (`src/App/LightWeight.App/Exceptions`) convierte toda excepción en `ProblemDetails`. Las excepciones de cada módulo heredan de `BusinessException` (400); añade `INotFoundException` (404) o `IConflictException` (409) cuando corresponda. Los validadores dan 400 con `errors` por campo y `UnauthorizedAccessException` da 403, nunca 401, porque el front responde a los 401 renovando el token. Cualquier otra excepción es un fallo de programación: 500 sin detalles.
- **Logs:** los módulos usan `ILogger` y Serilog solo aparece en `App`. Se configuran en `appsettings.json`: consola y un fichero por día en `logs/` (31 días). Nunca se registran datos personales, tokens, códigos OTP ni el contenido de los eventos. Con Docker, los ficheros están en el volumen `api-logs`.
- **Frontend:** componentes standalone, estado en stores con signals y navegación siempre con `routerLink` / `Router` (nunca `href`, que recarga la app).
