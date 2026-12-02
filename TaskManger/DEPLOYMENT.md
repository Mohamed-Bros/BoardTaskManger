
TaskFlow targets .NET 10 and stores accounts and workspaces in SQL Server through EF Core and ASP.NET Core Identity.

## Create schema migrations for future changes

From the project directory, restore the pinned EF command-line tool before adding a migration:

```powershell
dotnet tool restore
dotnet ef migrations add DescribeYourSchemaChange
```

Commit the generated migration files. The app applies committed migrations when it starts.
