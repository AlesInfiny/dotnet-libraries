using System.Data.Common;
using Maris.Data.Testing.Xunit;

namespace Maris.Data.Testing.Tests.Xunit;

[Collection(nameof(ExecuteSqlSettingsCollection))]
public sealed class ExecuteSqlSettingsTest : IDisposable
{
    public ExecuteSqlSettingsTest()
    {
        ExecuteSqlSettings.Reset();
    }

    public void Dispose()
    {
        ExecuteSqlSettings.Reset();
    }

    [Fact]
    public void DefaultTestDataDirectory_IsTestDataFolderUnderBaseDirectory()
    {
        // Arrange
        var expected = Path.Combine(AppContext.BaseDirectory, "TestData");

        // Act
        var actual = ExecuteSqlSettings.DefaultTestDataDirectory;

        // Assert
        Assert.Equal(expected, actual);
    }

    [Fact]
    public void AddDefaultDatabase_WithoutOptions_UsesLibraryDefaults()
    {
        // Arrange
        Func<DbConnection> factory = () => new FakeDbConnection();

        // Act
        ExecuteSqlSettings.AddDefaultDatabase(factory);

        // Assert
        var actual = ExecuteSqlSettings.GetDatabase(null);
        Assert.Same(factory, actual.ConnectionFactory);
        Assert.Equal(ExecuteSqlSettings.DefaultTestDataDirectory, actual.TestDataDirectory);
        Assert.Null(actual.CommandTimeout);
    }

    [Fact]
    public void AddDefaultDatabase_WithOptions_UsesConfiguredSettings()
    {
        // Act
        ExecuteSqlSettings.AddDefaultDatabase(() => new FakeDbConnection(), options =>
        {
            options.TestDataDirectory = "DefaultTestData";
            options.CommandTimeout = 120;
        });

        // Assert
        var actual = ExecuteSqlSettings.GetDatabase(null);
        Assert.Equal(Path.Combine(AppContext.BaseDirectory, "DefaultTestData"), actual.TestDataDirectory);
        Assert.Equal(120, actual.CommandTimeout);
    }

    [Fact]
    public void AddDefaultDatabase_ConnectionFactoryIsNull_ThrowsArgumentNullException()
    {
        // Act
        var action = () => ExecuteSqlSettings.AddDefaultDatabase(null!);

        // Assert
        Assert.Throws<ArgumentNullException>("connectionFactory", action);
        Assert.Throws<InvalidOperationException>(() => ExecuteSqlSettings.GetDatabase(null));
    }

    [Fact]
    public void AddDefaultDatabase_CalledTwice_ThrowsInvalidOperationExceptionAndKeepsRegisteredDatabase()
    {
        // Arrange
        Func<DbConnection> factory = () => new FakeDbConnection();
        ExecuteSqlSettings.AddDefaultDatabase(factory);

        // Act
        var action = () => ExecuteSqlSettings.AddDefaultDatabase(() => new FakeDbConnection());

        // Assert
        Assert.Throws<InvalidOperationException>(action);
        Assert.Same(factory, ExecuteSqlSettings.GetDatabase(null).ConnectionFactory);
    }

    [Fact]
    public void AddDefaultDatabase_ExceptionInConfigure_DoesNotRegisterDatabase()
    {
        // Act
        var action = () => ExecuteSqlSettings.AddDefaultDatabase(() => new FakeDbConnection(), options => options.CommandTimeout = -1);

        // Assert
        Assert.Throws<ArgumentOutOfRangeException>(action);
        Assert.Throws<InvalidOperationException>(() => ExecuteSqlSettings.GetDatabase(null));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void AddDatabase_NullOrWhiteSpaceName_ThrowsArgumentException(string? name)
    {
        // Act
        var action = () => ExecuteSqlSettings.AddDatabase(name!, () => new FakeDbConnection());

        // Assert
        Assert.Throws<ArgumentException>("name", action);
    }

    [Fact]
    public void AddDatabase_ConnectionFactoryIsNull_ThrowsArgumentNullException()
    {
        // Act
        var action = () => ExecuteSqlSettings.AddDatabase("Orders", null!);

        // Assert
        Assert.Throws<ArgumentNullException>("connectionFactory", action);
    }

    [Fact]
    public void AddDatabase_DuplicateName_ThrowsArgumentExceptionAndKeepsRegisteredDatabase()
    {
        // Arrange
        Func<DbConnection> factory = () => new FakeDbConnection();
        ExecuteSqlSettings.AddDatabase("Orders", factory);

        // Act
        var action = () => ExecuteSqlSettings.AddDatabase("Orders", () => new FakeDbConnection());

        // Assert
        var exception = Assert.Throws<ArgumentException>("name", action);
        Assert.Contains("Orders", exception.Message);
        Assert.Same(factory, ExecuteSqlSettings.GetDatabase("Orders").ConnectionFactory);
    }

    [Fact]
    public void AddDatabase_NamesDifferOnlyInCase_RegistersAsDifferentDatabases()
    {
        // Arrange
        Func<DbConnection> upperFactory = () => new FakeDbConnection();
        Func<DbConnection> lowerFactory = () => new FakeDbConnection();

        // Act
        ExecuteSqlSettings.AddDatabase("Orders", upperFactory);
        ExecuteSqlSettings.AddDatabase("orders", lowerFactory);

        // Assert
        Assert.Same(upperFactory, ExecuteSqlSettings.GetDatabase("Orders").ConnectionFactory);
        Assert.Same(lowerFactory, ExecuteSqlSettings.GetDatabase("orders").ConnectionFactory);
    }

    [Fact]
    public void AddDatabase_ExceptionInConfigure_DoesNotRegisterDatabase()
    {
        // Act
        var action = () => ExecuteSqlSettings.AddDatabase("Orders", () => new FakeDbConnection(), options => options.CommandTimeout = -1);

        // Assert
        Assert.Throws<ArgumentOutOfRangeException>(action);
        Assert.Throws<InvalidOperationException>(() => ExecuteSqlSettings.GetDatabase("Orders"));
    }

    [Fact]
    public void AddDatabase_WithoutOptions_UsesLibraryDefaultsInsteadOfDefaultDatabaseSettings()
    {
        // Arrange
        ExecuteSqlSettings.AddDefaultDatabase(() => new FakeDbConnection(), options =>
        {
            options.TestDataDirectory = "DefaultTestData";
            options.CommandTimeout = 120;
        });
        Func<DbConnection> factory = () => new FakeDbConnection();

        // Act
        ExecuteSqlSettings.AddDatabase("Orders", factory);

        // Assert
        // 既定のデータベースの設定は引き継がない。
        var actual = ExecuteSqlSettings.GetDatabase("Orders");
        Assert.Same(factory, actual.ConnectionFactory);
        Assert.Equal(ExecuteSqlSettings.DefaultTestDataDirectory, actual.TestDataDirectory);
        Assert.Null(actual.CommandTimeout);
    }

    [Fact]
    public void AddDatabase_WithOptions_UsesConfiguredSettings()
    {
        // Act
        ExecuteSqlSettings.AddDatabase("Orders", () => new FakeDbConnection(), options =>
        {
            options.TestDataDirectory = "OrdersTestData";
            options.CommandTimeout = 0;
        });

        // Assert
        var actual = ExecuteSqlSettings.GetDatabase("Orders");
        Assert.Equal(Path.Combine(AppContext.BaseDirectory, "OrdersTestData"), actual.TestDataDirectory);
        Assert.Equal(0, actual.CommandTimeout);
    }

    [Fact]
    public void AddDatabase_BeforeAddDefaultDatabase_DoesNotAffectEachOther()
    {
        // Act
        ExecuteSqlSettings.AddDatabase("Orders", () => new FakeDbConnection(), options => options.CommandTimeout = 300);
        ExecuteSqlSettings.AddDefaultDatabase(() => new FakeDbConnection(), options => options.CommandTimeout = 120);

        // Assert
        Assert.Equal(300, ExecuteSqlSettings.GetDatabase("Orders").CommandTimeout);
        Assert.Equal(120, ExecuteSqlSettings.GetDatabase(null).CommandTimeout);
    }

    [Fact]
    public void GetDatabase_OptionsChangedAfterRegistration_IsNotAffected()
    {
        // Arrange
        ExecuteSqlDatabaseOptions? capturedOptions = null;
        ExecuteSqlSettings.AddDatabase("Orders", () => new FakeDbConnection(), options =>
        {
            options.CommandTimeout = 120;
            capturedOptions = options;
        });
        capturedOptions!.CommandTimeout = 300;

        // Act
        var actual = ExecuteSqlSettings.GetDatabase("Orders");

        // Assert
        Assert.Equal(120, actual.CommandTimeout);
    }

    [Fact]
    public void GetDatabase_DefaultDatabaseNotRegistered_ThrowsInvalidOperationException()
    {
        // Arrange
        // 名前付きのデータベースを登録していても、既定のデータベースの代わりには使用しない。
        ExecuteSqlSettings.AddDatabase("Orders", () => new FakeDbConnection());

        // Act
        var action = () => ExecuteSqlSettings.GetDatabase(null);

        // Assert
        var exception = Assert.Throws<InvalidOperationException>(action);
        Assert.Contains(nameof(ExecuteSqlSettings.AddDefaultDatabase), exception.Message);
    }

    [Fact]
    public void GetDatabase_NotRegisteredName_ThrowsInvalidOperationExceptionWithRegisteredNames()
    {
        // Arrange
        ExecuteSqlSettings.AddDatabase("Orders", () => new FakeDbConnection());
        ExecuteSqlSettings.AddDatabase("Inventory", () => new FakeDbConnection());

        // Act
        var action = () => ExecuteSqlSettings.GetDatabase("Order");

        // Assert
        var exception = Assert.Throws<InvalidOperationException>(action);
        Assert.Contains("'Order'", exception.Message);
        Assert.Contains("'Inventory', 'Orders'", exception.Message);
    }

    [Fact]
    public void Reset_RemovesAllDatabases()
    {
        // Arrange
        ExecuteSqlSettings.AddDefaultDatabase(() => new FakeDbConnection());
        ExecuteSqlSettings.AddDatabase("Orders", () => new FakeDbConnection());

        // Act
        ExecuteSqlSettings.Reset();

        // Assert
        Assert.Throws<InvalidOperationException>(() => ExecuteSqlSettings.GetDatabase(null));
        Assert.Throws<InvalidOperationException>(() => ExecuteSqlSettings.GetDatabase("Orders"));

        // 削除後は再登録できる。
        ExecuteSqlSettings.AddDefaultDatabase(() => new FakeDbConnection());
        ExecuteSqlSettings.AddDatabase("Orders", () => new FakeDbConnection());
    }
}
