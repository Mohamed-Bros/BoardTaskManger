# Deploy TaskFlow to MonsterASP

TaskFlow targets .NET 10 and stores accounts and workspaces in SQL Server through EF Core and ASP.NET Core Identity.

## 1. Create the website and database

1. Create a website in the [MonsterASP control panel](https://admin.monsterasp.net/) and select .NET 10.
2. Create a SQL Server database and database user. Copy the **website/application connection string** from the database details in the control panel. Use that connection string for the hosted website, not the public endpoint intended for external SSMS connections.
3. Ensure the database user can create and alter tables and read/write data. On its first start, TaskFlow applies its EF Core migrations automatically.

## 2. Add the connection string to the website settings

In the website's **Environment Variables** settings, add:

| Name | Value |
| --- | --- |
| `ConnectionStrings__TaskFlow` | The SQL Server connection string copied from MonsterASP |
| `ASPNETCORE_ENVIRONMENT` | `Production` |

Save the settings before publishing so the app can connect to SQL Server during its first startup. Keep the connection string private: do not put it in any `appsettings*.json` file, GitHub, or a message. `appsettings.Production.json` contains only non-secret production logging and host settings; the database connection string must be configured as the `ConnectionStrings__TaskFlow` environment variable in MonsterASP.

For local development, put the connection string in .NET user secrets instead:

```powershell
dotnet user-secrets set "ConnectionStrings:TaskFlow" "<connection string>" --project TaskManger.csproj
```

## 3. Publish from GitHub

The project file is `TaskManger/TaskManger.csproj` relative to the repository root.

1. Push the project and its EF migration files to GitHub. Do not commit credentials.
2. In the MonsterASP control panel, connect the repository and select the branch to deploy. For a private repository, provide a GitHub personal access token only in the control panel.
3. Choose **Build .NET app**, select `TaskManger/TaskManger.csproj`, and run **Pull latest** followed by **Build & publish**.
4. In the website's runtime settings, use .NET 10 and the **InProcess** hosting model.

MonsterASP builds .NET deployments with `dotnet publish`; on the Free plan, publishing is manual. See the [MonsterASP GitHub deployment guide](https://www.monsterasp.net/GitHub-Deploy/) and [.NET 10 hosting details](https://www.monsterasp.net/.NET10-Hosting/).

Alternatively, download the site's Visual Studio publish profile from the control panel and publish the project using Web Deploy.

## 4. Turn on HTTPS and verify the site

Enable the site's HTTPS certificate in the control panel. TaskFlow redirects HTTP to HTTPS and marks its sign-in cookie as secure.

After publishing:

1. Check the website's application logs. A missing `ConnectionStrings__TaskFlow` setting or a SQL connection/permission error will prevent startup.
2. Open the HTTPS site, create an account, and check that its private workspace appears.
3. Sign out and back in, then verify the workspace is still there. Create a second account to confirm it receives a separate workspace.
4. Configure database backups in the hosting control panel.

The initial EF migration creates the schema in the hosted database. It does not import data from the old local SQLite file or the previous custom SQL tables; the first deployment starts with an empty database.

## Create schema migrations for future changes

From the project directory, restore the pinned EF command-line tool before adding a migration:

```powershell
dotnet tool restore
dotnet ef migrations add DescribeYourSchemaChange
```

Commit the generated migration files. The app applies committed migrations when it starts.
