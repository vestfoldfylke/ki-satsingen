# ki-satsingen

## Docs
- [Knowledge files in chat](docs/knowledge-files.md): how attached files become knowledge files the model can read

## Hosting
Host on Linux. Windows works for local development, but hosting on Windows is not tested or supported: the attachment temp folder relies on Unix file permissions and on one app process per temp folder.

## Entra App Registration permissions

This app requires the following `Microsoft Graph` permissions:
- Delegated
  - User.Read
- Application
  - User.Read.All

## Database cleanup

Database cleanup is performed at given time targets set in **DatabaseCleanup** configuration sections.

Both `TargetTime` and `Retention` needs to be defined and have valid values for a configuration section to be enabled.

### TargetTime

The `TargetTime` configuration is specified as "`hour`:`minute`:`second`", representing when the cleanup should start.<br />
Allowed value range: **>= *00:00:00* and <= *23:59:59***

### Retention

The `Retention` configuration is specified as "`days`.`hours`:`minutes`:`seconds`", representing how old an item can be before it will be deleted.<br />
Minimum value: **1.00:00:00** - Needs to be at least 1 day.<br />
Maximum value: Go nuts

#### ChatCleanup

Chat cleanup is performed at the given `TargetTime` set in **DatabaseCleanup.ChatCleanup.TargetTime** configuration.<br />
Chats older than the specified retention given by `Retention` set in **DatabaseCleanup.ChatCleanup.Retention** configuration, will be deleted at the given `TargetTime`.

## Dev
- First setup and run local dev-db with docker `docker compose up -d`
- create appsettings.Development.json
```json5
{
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.AspNetCore": "Warning"
    }
  },
  "EntraAuthConfiguration": {
    "Instance": "https://login.microsoftonline.com",
    "TenantId": "<tenant-id>",
    "ClientId": "<client-id>",
    "ClientSecret": "<client-secret>",
    "CallbackPath": "/signin-oidc",
    "Audience": "<application-id-uri-from-appreg>",
    "SignedOutCallbackPath": "/signout-callback-oidc",
    "AppRoleAdministrator": "Administrator",
    "AppRoleUser": "User",
    "AppRoleMetrics": "Metrics",
    "AppRoleContributor": "Contributor"
  },
  "OpenAI": {
    "ApiKey": "sk-proj-...."
  },
  "Mistral": {
    "ApiKey": "kijoij..."
  },
  // Required: the app does not start without it. Uploaded images are read
  // by Mistral Small, set in ImageConversionModel.
  "ImageConversion": {
    "MistralApiKey": "kijoij..."
  },
  "ConnectionStrings": {
    "DefaultConnection": "Host=localhost;Port=5432;Database=kisatsingen_dev_db;Username=kisatsingen_web_app;Password=kisatsingen_web_app_local_dev_pass;SSL Mode=Prefer;Trust Server Certificate=true",
    "MigrationConnection": "Host=localhost;Port=5432;Database=kisatsingen_dev_db;Username=local_user;Password=local_password;SSL Mode=Prefer;Trust Server Certificate=true"
  },
  "KnowledgeFile": {
    "MaxEstimatedTokenCount": "500000"
  },
  // Optional: without it the search_web tool is not offered, and a warning is
  // logged at startup. Searches run through OpenAI, set in WebSearchModel.
  "WebSearch": {
    "OpenAIApiKey": "sk-proj-...."
  },
  // Optional (default value shown below)
  // "Attachments": {
  //   "MaxFileBytes": 52428800,              // 50 MiB
  //   "MaxPendingFilesPerUser": 10,
  //   "MaxPendingBytesPerUser": 209715200,   // 200 MiB
  //   "MaxPendingBytesPerInstance": 2097152000 // 2000 MiB
  // },
  // "UsageQuota": {
  //   // Per user per month. At a rate of 1m in ModelQuotaRates, the default
  //   // 10 000 000 is 10M tokens; at 0.1m, 100M tokens.
  //   "DefaultLimitQuotaUnits": 10000000
  // },
  // "KnowledgeFilePipeline": {
  //   "MaxConcurrentLocalConversions": 2,    // default: the number of CPU cores
  //   "MaxConcurrentRemoteConversions": 8,   // higher uses more memory and can hit the provider's rate limit
  //   "ConversionTimeout": "00:02:00"
  // },
  // "DatabaseCleanup": {
  //   "ChatCleanup": {
  //     "Retention": "30.00:00:00",
  //     "TargetTime": "03:00:00"
  //   }
  // },
  // "Graph": {
  //   "BaseUrl": "https://graph.microsoft.com/v1.0",
  //   "Scope": "https://graph.microsoft.com/.default"
  // }
}
```
- run app `dotnet watch --project kisatsingen`

### Formatting
Rules live in `.editorconfig`. `dotnet format` covers C# only; Razor markup is formatted by hand (see [CONTRIBUTING.md](CONTRIBUTING.md)).
- Check: `dotnet format --verify-no-changes`
- Fix: `dotnet format`

### Designsystemet theme
The theme (colours, font, border radius) is defined in `kisatsingen/browser-designsystemet/designsystemet.config.json`. The build generates the theme CSS from it, and the generated files are not committed.

To upgrade Designsystemet, set the same exact version on all three `@digdir` packages in `kisatsingen/browser-designsystemet/package.json`, then run `npm install` and build. The generated theme must match the tokens `@digdir/designsystemet-css` reads.

### Local db
#### Startup Postgres
- `docker compose up -d`

#### Stop Postgres
- `docker compose down`

#### How to reset local db (wipes data as well)
- `docker compose down -v`
- `docker compose up -d`

### AI-Tools

#### Update template for `CreatePresentationTool`

- Replace template in `kisatsingen/Services/Presentations/Templates`
- Run tests
- Start ki-satsingen on your machine and make sure a newly created presentation is good

#### Update templates for `CreateWordDocumentTool` and `CreateMeetingDocumentTool`

- Replace the template in `kisatsingen/Services/WordDocuments/Templates`, keeping its file name:
  - `vestfold-enkel-wordmal.dotx` (Simple)
  - `vestfold_rapportmal.dotx` (Report: cover, table of contents, back page)
  - `vestfold-moteinnkalling-referatmal.dotx` (meeting notice and minutes)
- Make sure the style ids in `WordStyles` still exist in the templates, including the `FKListe` list style
- Run tests; a template whose structure changed fails them with a message naming the class to update (`ReportLayout`, `MeetingForm`, `AgendaTable`, ...)
- Start ki-satsingen on your machine and make sure newly created documents open in Word without a repair prompt

Be nice
