<!-- textlint-disable ja-technical-writing/sentence-length -->
# Maris.Data.Testing

[![Apache License v2](https://img.shields.io/github/license/AlesInfiny/dotnet-libraries?style=for-the-badge&color=purple)][Apache License v2]
[![Maris.Data.Testing](https://img.shields.io/nuget/v/Maris.Data.Testing?style=for-the-badge&logo=nuget)][NuGet Maris.Data.Testing]
[![Release date](https://img.shields.io/github/release-date/AlesInfiny/dotnet-libraries?style=for-the-badge&logo=github)][GitHub Release]

[日本語版](https://github.com/AlesInfiny/dotnet-libraries/blob/main/src/Maris.Data.Testing/README.ja.md)

This library provides an xUnit attribute that executes SQL files before or after each test method, in order to set up and clean up test data.
It depends only on [ADO.NET `DbConnection`][DbConnection Web], so it can be used with any database product that has an ADO.NET provider.

## Install

Run the following command in Package Manager Console or Command Prompt to install `Maris.Data.Testing`.

- Package Manager Console

```winbatch
Install-Package Maris.Data.Testing
```

- Command Prompt

```bash
dotnet add package Maris.Data.Testing
```

## Usage

1. [Install template for xUnit v3][Install xUnit template], and run `dotnet new xunit3` to create a test project.
1. Install `Maris.Data.Testing` and the ADO.NET provider of your database (e.g. `Microsoft.Data.SqlClient`) in the test project.
1. Put the SQL files in the `TestData` folder of the test project, and copy them to the output directory.

    ```xml title="*.csproj"
    <ItemGroup>
      <Content Include="TestData\**\*.sql" CopyToOutputDirectory="PreserveNewest" />
    </ItemGroup>
    ```

1. Before any test runs, register the default database by `Maris.Data.Testing.Xunit.ExecuteSqlSettings.AddDefaultDatabase`.
   Pass a function that creates a new, unopened `DbConnection` as the first argument.
   An [assembly fixture][xUnit assembly fixture] is a good place to do this.

    ```csharp title="DatabaseFixture.cs"
    using Maris.Data.Testing.Xunit;
    using Microsoft.Data.SqlClient;
    using Xunit;

    [assembly: AssemblyFixture(typeof(Maris.Tests.DatabaseFixture))]

    namespace Maris.Tests;

    public class DatabaseFixture
    {
        public DatabaseFixture()
        {
            var connectionString = "...";
            ExecuteSqlSettings.AddDefaultDatabase(() => new SqlConnection(connectionString));
        }
    }
    ```

1. Add `Maris.Data.Testing.Xunit.ExecuteSqlAttribute` to the test method or the test class.
   Specify the timing (`SqlExecutionPhase.BeforeTest` or `SqlExecutionPhase.AfterTest`) and the paths of the SQL files relative to the `TestData` folder.

    ```csharp title="TestClass1.cs"
    using Maris.Data.Testing.Xunit;
    using Xunit;

    namespace Maris.Tests;

    public class TestClass1
    {
        [Fact]
        [ExecuteSql(SqlExecutionPhase.BeforeTest, "Products/Insert.sql")]
        [ExecuteSql(SqlExecutionPhase.AfterTest, "Products/Delete.sql")]
        public void TestMethod()
        {
            // Test data inserted by Products/Insert.sql is available here.
            // Products/Delete.sql is executed after the test, even if the test method fails.
        }
    }
    ```

## Using multiple databases

Register a named database by `ExecuteSqlSettings.AddDatabase`, and specify the name in the `Database` property of the attribute.
The attributes without `Database` execute the SQL files on the default database registered by `ExecuteSqlSettings.AddDefaultDatabase`.

```csharp title="DatabaseFixture.cs"
public class DatabaseFixture
{
    public DatabaseFixture()
    {
        // The default database
        ExecuteSqlSettings.AddDefaultDatabase(
            () => new SqlConnection(mainConnectionString),
            options =>
            {
                options.CommandTimeout = 120;

                // TestDataDirectory is not set, so the TestData folder in the output directory is used.
            });

        // A named database
        ExecuteSqlSettings.AddDatabase(
            Databases.Orders,
            () => new SqlConnection(ordersConnectionString),
            options =>
            {
                options.TestDataDirectory = "TestData/Orders";

                // CommandTimeout is not set, so the default of the provider is used.
                // The value 120 set for the default database is not inherited.
            });
    }
}

public static class Databases
{
    public const string Orders = "Orders";
}
```

```csharp title="TestClass1.cs"
[Fact]
[ExecuteSql(SqlExecutionPhase.BeforeTest, "Customers/Insert.sql")]
[ExecuteSql(SqlExecutionPhase.BeforeTest, "Insert.sql", Database = Databases.Orders)]
[ExecuteSql(SqlExecutionPhase.AfterTest, "Customers/Delete.sql")]
[ExecuteSql(SqlExecutionPhase.AfterTest, "Delete.sql", Database = Databases.Orders)]
public void TestMethod()
{
}
```

- Database names are case-sensitive.
  To avoid typos, it is recommended to define the names as constants.
- If a name that is not registered is specified, an exception is thrown when the SQL files are executed, and the test fails.
- If an attribute without `Database` is executed and the default database is not registered, an exception is also thrown, and the test fails.
  If you use only named databases, do not use attributes without `Database`.
- Registering the default database twice, or registering a database with a name that is already registered, throws an exception.
- `AddDefaultDatabase` and `AddDatabase` can be called in any order.
- See [Per-database settings](#per-database-settings) for the settings of each database.
- Transactions across databases are not supported.
  See [Notes](#notes) for details.

## Per-database settings

The second parameter of `AddDefaultDatabase` and the third parameter of `AddDatabase` configure the following items for each database.
The library defaults are used for the items not set.
Values set for other databases are not inherited.

- `TestDataDirectory`

  The base folder of the SQL files.
  The default is the `TestData` folder in the output directory (`ExecuteSqlSettings.DefaultTestDataDirectory`).
  A relative path is resolved against the output directory, not the current directory.

- `CommandTimeout`

  The command timeout (in seconds) for executing the SQL files.
  The default is `null`, which uses the default of the ADO.NET provider (30 seconds for SqlClient).
  Set a larger value if needed, for example when inserting a large amount of test data.

## Behavior

- The paths of the SQL files must be relative to the base folder of the SQL files (`TestDataDirectory`).
  If an absolute path is specified, an exception is thrown before connecting to the database, and the test fails.
- The SQL files specified in one attribute are executed in the specified order within one transaction.
  If any of them fails, the transaction is rolled back and the test fails.
- When multiple attributes with the same timing are added, the execution order among the attributes is not guaranteed.
  This is because xUnit gets the attributes by reflection, and the order of the returned attributes is not defined by the .NET specification.
  Specify the SQL files that depend on the order, such as inserting into parent and child tables, in one attribute.

    ```csharp
    // Not recommended: The order among the attributes is not guaranteed, so Child.sql may be executed first.
    [ExecuteSql(SqlExecutionPhase.BeforeTest, "Parent.sql")]
    [ExecuteSql(SqlExecutionPhase.BeforeTest, "Child.sql")]

    // Recommended: The SQL files specified in one attribute are executed in the specified order.
    [ExecuteSql(SqlExecutionPhase.BeforeTest, "Parent.sql", "Child.sql")]
    ```

- The SQL files specified with `SqlExecutionPhase.AfterTest` are executed even if the test method fails.
  However, they are not executed if the SQL files specified with `SqlExecutionPhase.BeforeTest` fail, regardless of the order of the attributes.
  This is because xUnit calls neither the test method nor `After` of any attribute when `Before` of an attribute throws an exception.
  In this case, the data inserted by the SQL files executed in other attributes before the failure remains, because they have already been committed.

    ```csharp
    [ExecuteSql(SqlExecutionPhase.BeforeTest, "A.sql")]       // Succeeds and is committed.
    [ExecuteSql(SqlExecutionPhase.BeforeTest, "B.sql")]       // Fails and is rolled back.
    [ExecuteSql(SqlExecutionPhase.AfterTest, "Cleanup.sql")]  // Not executed, so the data inserted by A.sql remains.
    ```

  To leave no data when the SQL files specified with `SqlExecutionPhase.BeforeTest` fail, specify the SQL files in one attribute.
  The SQL files specified in one attribute are executed within one transaction, so all of them are rolled back if any of them fails.

    ```csharp
    [ExecuteSql(SqlExecutionPhase.BeforeTest, "A.sql", "B.sql")]  // If B.sql fails, A.sql is also rolled back.
    [ExecuteSql(SqlExecutionPhase.AfterTest, "Cleanup.sql")]
    ```

- The content of each SQL file is executed as a single command.
  Database-specific batch separators such as `GO` in SQL Server are not supported. Split such SQL into separate files.
- Files containing only white space are skipped.

## Notes

- xUnit runs test classes in different test collections in parallel by default.
  If the tests in different classes manipulate the same tables, put those classes in the same [test collection][xUnit collection], or disable parallelization.
- In some database products such as MySQL and Oracle Database, executing DDL (such as `CREATE TABLE` and `TRUNCATE`) causes an implicit commit.
  If the SQL files contain DDL, the changes made before a failure may not be rolled back even if the execution of the SQL files fails.
- When using multiple databases, transactions across databases are not supported.
  If the SQL files specified with `SqlExecutionPhase.BeforeTest` fail on one database, the data already committed on the other databases is not rolled back.
  In addition, the SQL files specified with `SqlExecutionPhase.AfterTest` are not executed on any database, so the inserted data remains.
  Because the execution order among the attributes is not guaranteed, SQL files that depend on the order across databases cannot be specified either.

## Dependencies

- [xunit.v3.extensibility.core][NuGet xUnit v3]

  The package used for developing xUnit v3 extensions.
  `Maris.Data.Testing` only supports the unit test project with xUnit v3.

## License

[Apache License Version 2.0][Apache License v2]

[DbConnection Web]:https://learn.microsoft.com/en-us/dotnet/api/system.data.common.dbconnection
[Install xUnit template]:https://xunit.net/docs/getting-started/v3/cmdline#install-the-net-sdk-templates
[xUnit assembly fixture]:https://xunit.net/docs/shared-context#assembly-fixture
[xUnit collection]:https://xunit.net/docs/running-tests-in-parallel
[GitHub Release]:https://github.com/AlesInfiny/dotnet-libraries/releases
[NuGet Maris.Data.Testing]:https://www.nuget.org/packages/Maris.Data.Testing
[NuGet xUnit v3]:https://www.nuget.org/packages/xunit.v3.extensibility.core/
[Apache License v2]:https://github.com/AlesInfiny/dotnet-libraries/blob/main/LICENSE
