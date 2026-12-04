# Panoramic Admin

Starter admin web app built with .NET 10 Blazor Web App, Interactive Server rendering, and MudBlazor.

## Run locally

From this directory:

```bash
dotnet run
```

Open the URL printed by the .NET CLI. The dashboard is at `/` and the sample user list is at `/users`.

### Local development secrets

PanoramicAdmin loads a `.env` file from this directory when running in the
Development environment. Copy `.env.example` to `.env` and set
`WhatsAppBot__ApiKey` to the same secret used as `PANORAMIC_API_TOKEN` by the
WhatsApp bot:

```powershell
Copy-Item .env.example .env
notepad .env
```

The `.env` file is ignored by Git. Do not commit or share it. Existing process
environment variables take precedence over values in `.env`. Restart the app
after changing the file.

### Action Plan email through Power Automate

Create a cloud flow with the **When an HTTP request is received** trigger and
the **Office 365 Outlook — Send an email (V2)** action. Use this request schema:

```json
{
  "type": "object",
  "properties": {
    "to": { "type": "string" },
    "subject": { "type": "string" },
    "bodyHtml": { "type": "string" }
  },
  "required": ["to", "subject", "bodyHtml"]
}
```

Map `to`, `subject`, and `bodyHtml` from the trigger body to the matching
fields in **Send an email (V2)**. A **Response** action after sending is
optional: if added, use status code `200` and body `{"sent": true}`. Without a
Response action, Power Automate returns `202 Accepted`; the application reports
that the flow accepted the request and advises checking its run history, rather
than claiming the email was sent. Configure the flow's HTTP invoke URL as
`PowerAutomate__ActionPlanEmailFlowUrl` in `.env` for development or as an
environment variable in the deployed app. The invoke URL contains a secret
signature; do not commit or share it. The HTTP trigger may require a Power
Automate Premium license, depending on the tenant's licensing.

Run `Database/Scripts/Create_ProjectIssueFollowUp.sql` against `db_panoramic`
to enable follow-up links. Set `ProjectIssueFollowUp__BaseUrl` to the application
base URL that PICs can open from the office network. HTTPS is recommended. For
an HTTP-only private office network, explicitly set
`ProjectIssueFollowUp__AllowInsecureHttp=true`; HTTP hosts must resolve only to
private network addresses, and `localhost` is not allowed. HTTP does not encrypt
the follow-up token or submitted feedback in transit, so use only on a trusted
internal network. Each email gets a unique
follow-up link that expires after 30 days and is usable once. The browser opens
a read-only summary and allows the recipient to submit feedback with a changed
active status; the current feedback is preserved in the saved history.

## Live reload in VS Code

From the workspace root, open the Command Palette, choose **Tasks: Run Task**, and select **Watch PanoramicAdmin (Hot Reload)**. Alternatively, from this directory, run:

```bash
dotnet watch run --urls http://localhost:5087
```

Keep the watch process running while editing. Razor and CSS changes are applied automatically in the browser when supported by Hot Reload. Stop any other PanoramicAdmin process using port `5087` first. Changes to startup configuration or dependencies may still require a full restart.

## Structure

- `Components/Pages` contains the dashboard and Razor UI.
- `ViewModels` contains page-specific presentation state and filtering.
- `Services` contains data access abstractions and the sample in-memory implementation.
- `Models` contains application data types.

The dashboard metrics and user list are sample data. Replace `InMemoryUserService` with a persistent implementation and connect the dashboard to real data before production use. Authentication and authorization have not been configured yet.

## Master Project logo setup

Run `Database/Scripts/Create_MasterProject.sql` against `db_panoramic`. The
script adds a `LogoIcon` column to an existing `pano_MasterProject` table and
assigns the default folder icon to existing projects. Project logos can then be
selected from the built-in icon list in the Master Project page.

## Master Category Project database setup

Run `Database/Scripts/Create_MasterCategoryProject.sql` against `db_panoramic`.
If `pano_master_status` exists, the script renames it to
`pano_master_category_project` and renames its `Status` column to
`CategoryProject`, preserving existing rows.

## Master Roles and Master PIC

Run `Database/Scripts/Create_MasterPic.sql`, then
`Database/Scripts/Create_MasterRoles.sql` against `db_panoramic`.
Rerun `Create_MasterPic.sql` on an existing database to add the PIC Email field.
The Master Roles script creates `dbo.pano_master_roles` and imports any existing
non-empty Master PIC role values. Master PIC's Role field is selected from this
list; changing a role updates its assigned PICs, while a role in use cannot be
deleted.

The Virtual Office page displays Master PIC names assigned the
`Project Implementor` role in that room's details.

## Master Issue database setup

Run `Database/Scripts/Create_MasterIssue.sql` against `db_panoramic` to create
`dbo.pano_master_issue` with an `Issue` value and an `Active` checkbox value
that defaults to enabled. Active Master Issue values are the Status Project
choices in the Project Issue add and edit forms.

## Project Issue and Strategic Action database setup

Run `Database/Scripts/Create_MasterIssue.sql` and
`Database/Scripts/Create_StrategicAction.sql` against `db_panoramic` before
`Database/Scripts/Create_ProjectIssue.sql`. The Project Issue script creates the
issue table on a fresh database, or migrates an existing
`MasterActivityPlanId` column in place to `StrategicActionId` without deleting
issue rows, expands `StatusProject` to support the Master Issue field length,
and creates `pano_project_issue_action_plan` for multiple Action Plans per issue
plus `pano_project_issue_action_plan_pic` for assigning multiple PICs to each
Action Plan.
Existing `Deskripsi`, `PicId`, and `Feedback` values are migrated as the first
Action Plan, with the legacy columns retained as nullable fields. Each Action
Plan has its own Status (selected from active Master Issue values), one or more
PICs, and
optional Feedback. Legacy Action Plan status starts with its parent issue's
Status Project. For legacy IDs that have no matching Strategic Action, the
script inserts placeholder names (`Strategic Action {id}`) so the new foreign
key can be created. Existing Strategic Action rows are left unchanged. The
legacy `pano_master_activity_plan` table, if present, is not dropped.

## Scrum Monitoring database setup

Run `Database/Scripts/Create_ProductBacklogItem.sql` and then
`Database/Scripts/Create_ScrumProject.sql` against `db_panoramic` before
opening `/scrum-project`, `/omp-scrum-project`, or `/product-backlog-item`.
Both Scrum Monitoring menus use the same tables, scoped by initiative; existing
records are migrated to Smart Refueling and OMP has its own PBI numbering and
backlog. Product Backlog Items are
available in a Scrum Monitoring tab and retain the standalone route and
dedicated table. Each sprint can select a PBI; the sprint
stores that relationship, while a PBI's numeric Target Sprint remains a
separate estimate and is not linked to a Scrum Sprint. Clicking a PBI ID opens
its active sprint, or the most recently started sprint when none is active; the
PBI table's Status is the completion percentage for that same sprint, not an
editable PBI status. With no associated sprint, it shows `0% - Belum Ada Sprint`.
Sprint dates are limited to 14 calendar days including the start date. Scrum tasks include a category,
PIC selected from Master PIC, optional Estimated Hour, and Notes instead of
using Due Date. Rerun
`Database/Scripts/Create_ScrumProject.sql` on an existing database to add the
new task columns. Existing task and sprint records are preserved; existing
tasks have no category until edited, and the old DueDate column is retained
without being used by the application. Rerun
`Database/Scripts/Create_ProductBacklogItem.sql` on an existing database to
add initiative scope and numbering and create the PBI image metadata table.
Rerun `Database/Scripts/Create_ScrumProject.sql` to add initiative scope to
existing sprints. PBI images support JPG, PNG, and WebP,
with a 5 MB per-image limit and 10 images per item. New image files are stored
under `App_Data/PbiImages` outside the web root and served at `/uploads/pbi`.
Existing images in `wwwroot/uploads/pbi` remain accessible and do not need to
be moved. Preserve and back up both directories when deploying or moving the
application because SQL Server stores only image metadata and file names.
Files in both directories are excluded from the project watch list and publish
output, although creating files can still trigger a watch project refresh.
Restart `dotnet watch` after updating the project file. The deployed
application's storage must be retained separately during publishing.

## Local Scrum AI assistant

The `/scrum-assistant` page uses a local Ollama API to answer read-only questions
about Product Backlog Items, sprints, tasks, and blockers for Smart Refueling
and OMP. The application does not send this context to a cloud AI service and
the assistant cannot change database records.

Install and start Ollama on the application host, then download the default
model:

```powershell
ollama pull qwen3:14b
```

Configure `Ollama:BaseUrl` and `Ollama:Model` in `appsettings.json` or an
environment-specific configuration source. The defaults are
`http://localhost:11434/` and `qwen3:14b`. If Ollama runs on another machine,
set `BaseUrl` to an address reachable from the application server. Detail
records are retrieved with a relevance search from at most the 500 newest
records of each type; summary counts use all records. Answers are generated
locally and should be checked against the application data before use.

## RFID Tag Install database setup

The RFID Tag Install page reads equipment data from `tbl_r_equip` using the
`ConnectionStrings:RfidDb` connection string, which should be stored in User
Secrets rather than committed to the repository. Run
`Database/Scripts/Create_RfidTagManualUnit.sql` against `db_panoramic` to create
`dbo.pano_add_unit_rfid_tag`. The application stores each manually entered
additional unit count by District, Equip Class, and EGI in this table; clearing
the value and saving removes that entry.

## KPI Divisi database setup

Run `Database/Scripts/Create_KpiDivisi.sql` against `db_panoramic` before
opening `/kpi-divisi`. The script creates the KPI indicator table without
inserting sample records. Indicators and targets are stored separately by year;
the year selector includes years with existing indicators and a five-year
planning window. Add, edit, or delete indicators after selecting the year they
belong to. YTD Plan, Aktual, and Ach. values are not yet connected to a
realization data source.

## Feature Availability dashboard

Open `/feature-availability` to view `dbo.kpi_feature_availability` from
`db_panoramic`. Site and project filters are applied before averaging non-null
`actual` values by project and period. Only Project–Jobsite pairs listed under
SITES in Master Project are included in the dashboard and chart calculations.
The trend displays up to 12 periods through the
selected period and shows the achievement value at each point. The dashboard
compares MTD and YTD against a 90% target;
YTD is calculated as the average of each project's monthly averages
from January through the selected period. The MTD summary also shows actual
data coverage and the latest update time. The project comparison chart can
toggle between MTD and YTD achievement values, with actual labels above each
bar and the target shown as a dashed red line.
The detail matrix below the charts pivots actual values into jobsite columns,
with MTD/YTD modes, target-aware cell colors, sorting, search, and pagination.
Only jobsites with at least one non-null actual in the active period scope are
shown; zero remains a valid actual value. Project/site values are restricted
to the sites configured for each project in Master Project.
On narrow screens, the matrix can be scrolled horizontally while its project,
item, period, and header columns remain visible.
