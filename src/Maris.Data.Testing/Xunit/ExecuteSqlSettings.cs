using System.Collections.Concurrent;
using System.Data.Common;

namespace Maris.Data.Testing.Xunit;

/// <summary>
///  <see cref="ExecuteSqlAttribute"/> が SQL ファイルを実行するデータベースを登録します。
/// </summary>
/// <remarks>
///  <para>
///   テストの実行前（アセンブリフィクスチャーのコンストラクターなど）に一度だけ登録してください。
///   <see cref="ExecuteSqlAttribute.Database"/> を指定しない属性は、
///   <see cref="AddDefaultDatabase(Func{DbConnection}, Action{ExecuteSqlDatabaseOptions}?)"/> で登録した既定のデータベースに対して SQL ファイルを実行します。
///   <see cref="ExecuteSqlAttribute.Database"/> を指定した属性は、
///   <see cref="AddDatabase(string, Func{DbConnection}, Action{ExecuteSqlDatabaseOptions}?)"/> で登録した同じ名前のデータベースに対して SQL ファイルを実行します。
///  </para>
///  <para>
///   データベースごとの設定は、データベース間で引き継ぎません。
///   設定しなかった項目には、ライブラリの既定値を使用します。
///   そのため、 <see cref="AddDefaultDatabase(Func{DbConnection}, Action{ExecuteSqlDatabaseOptions}?)"/> と
///   <see cref="AddDatabase(string, Func{DbConnection}, Action{ExecuteSqlDatabaseOptions}?)"/> を呼び出す順序に制約はありません。
///  </para>
/// </remarks>
public static class ExecuteSqlSettings
{
    /// <summary>
    ///  SQL ファイルの基準フォルダーの既定値（出力フォルダー直下の TestData フォルダー）です。
    /// </summary>
    public static readonly string DefaultTestDataDirectory = Path.Combine(AppContext.BaseDirectory, "TestData");

    private static readonly ConcurrentDictionary<string, ResolvedDatabaseSettings> Databases = new(StringComparer.Ordinal);

    private static ResolvedDatabaseSettings? defaultDatabase;

    /// <summary>
    ///  既定のデータベースを登録します。
    ///  <see cref="ExecuteSqlAttribute.Database"/> を指定しない属性は、このデータベースに対して SQL ファイルを実行します。
    /// </summary>
    /// <param name="connectionFactory">
    ///  未オープンのデータベース接続を作成する処理。
    ///  作成された接続は <see cref="ExecuteSqlAttribute"/> がオープンし、使用後に破棄します。
    /// </param>
    /// <param name="configure">
    ///  データベースごとの設定を行う処理。
    ///  設定しなかった項目には、ライブラリの既定値を使用します。
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="connectionFactory"/> が <see langword="null"/> です。</exception>
    /// <exception cref="InvalidOperationException">既定のデータベースがすでに登録されています。</exception>
    public static void AddDefaultDatabase(Func<DbConnection> connectionFactory, Action<ExecuteSqlDatabaseOptions>? configure = null)
    {
        var database = CreateDatabase(connectionFactory, configure);
        if (Interlocked.CompareExchange(ref defaultDatabase, database, null) is not null)
        {
            throw new InvalidOperationException("既定のデータベースはすでに登録されています。");
        }
    }

    /// <summary>
    ///  名前付きのデータベースを登録します。
    ///  登録したデータベースに対して SQL ファイルを実行するには、 <see cref="ExecuteSqlAttribute.Database"/> に名前を指定します。
    /// </summary>
    /// <param name="name">データベースの名前。大文字と小文字を区別します。</param>
    /// <param name="connectionFactory">
    ///  未オープンのデータベース接続を作成する処理。
    ///  作成された接続は <see cref="ExecuteSqlAttribute"/> がオープンし、使用後に破棄します。
    /// </param>
    /// <param name="configure">
    ///  データベースごとの設定を行う処理。
    ///  設定しなかった項目には、ライブラリの既定値を使用します。
    ///  既定のデータベースやほかの名前付きのデータベースに設定した値は引き継ぎません。
    /// </param>
    /// <exception cref="ArgumentException">
    ///  <paramref name="name"/> が <see langword="null"/> または空白です。
    ///  または、同じ名前のデータベースがすでに登録されています。
    /// </exception>
    /// <exception cref="ArgumentNullException"><paramref name="connectionFactory"/> が <see langword="null"/> です。</exception>
    public static void AddDatabase(string name, Func<DbConnection> connectionFactory, Action<ExecuteSqlDatabaseOptions>? configure = null)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("データベースの名前を指定してください。", nameof(name));
        }

        var database = CreateDatabase(connectionFactory, configure);
        if (!Databases.TryAdd(name, database))
        {
            throw new ArgumentException($"名前 '{name}' のデータベースはすでに登録されています。", nameof(name));
        }
    }

    /// <summary>
    ///  SQL ファイルを実行するデータベースの設定を取得します。
    /// </summary>
    /// <param name="name">データベースの名前。 <see langword="null"/> の場合は既定のデータベース。</param>
    /// <returns>解決済みの設定。</returns>
    /// <exception cref="InvalidOperationException">
    ///  <paramref name="name"/> が <see langword="null"/> で、既定のデータベースが登録されていません。
    ///  または、指定した名前のデータベースが登録されていません。
    /// </exception>
    internal static ResolvedDatabaseSettings GetDatabase(string? name)
    {
        if (name is null)
        {
            return Volatile.Read(ref defaultDatabase)
                ?? throw new InvalidOperationException(
                    $"既定のデータベースが登録されていません。テストの実行前に、 {nameof(ExecuteSqlSettings)}.{nameof(AddDefaultDatabase)} で登録してください。");
        }

        if (!Databases.TryGetValue(name, out var database))
        {
            var registeredNames = Databases.Keys.OrderBy(key => key, StringComparer.Ordinal).Select(key => $"'{key}'").ToList();
            var registered = registeredNames.Count == 0 ? "なし" : string.Join(", ", registeredNames);
            throw new InvalidOperationException(
                $"名前 '{name}' のデータベースが登録されていません。テストの実行前に、 {nameof(ExecuteSqlSettings)}.{nameof(AddDatabase)} で登録してください。登録済みのデータベース: {registered}");
        }

        return database;
    }

    /// <summary>
    ///  登録したすべてのデータベースを削除し、初期状態に戻します。
    ///  ライブラリ自体のテストで、テストごとに状態を戻すために使用します。
    /// </summary>
    internal static void Reset()
    {
        Volatile.Write(ref defaultDatabase, null);
        Databases.Clear();
    }

    /// <summary>
    ///  SQL ファイルの基準フォルダーのパスを、出力フォルダーを基準とした絶対パスに解決します。
    /// </summary>
    /// <param name="value">フォルダーのパス。</param>
    /// <returns>解決後の絶対パス。</returns>
    /// <exception cref="ArgumentException"><paramref name="value"/> が <see langword="null"/> 、空白、またはパスとして無効です。</exception>
    internal static string ResolveTestDataDirectory(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException("TestData フォルダーのパスを指定してください。", nameof(value));
        }

        // 相対パスはテストランナーによって変わるカレントディレクトリではなく、出力フォルダーを基準に解決する。
        // 絶対パスはそのまま正規化し、相対パスのみ出力フォルダー基準で結合する。
        return Path.IsPathRooted(value)
            ? Path.GetFullPath(value)
            : Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, value));
    }

    /// <summary>
    ///  コマンドのタイムアウト時間が 0 以上であることを検証します。
    /// </summary>
    /// <param name="value">コマンドのタイムアウト時間（秒）。</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="value"/> が負の値です。</exception>
    internal static void ValidateCommandTimeout(int? value)
    {
        if (value < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(value), value, "コマンドのタイムアウト時間には 0 以上の値を指定してください。");
        }
    }

    /// <summary>
    ///  データベースごとの設定を行い、解決済みの設定を作成します。
    /// </summary>
    /// <param name="connectionFactory">未オープンのデータベース接続を作成する処理。</param>
    /// <param name="configure">データベースごとの設定を行う処理。</param>
    /// <returns>解決済みの設定。</returns>
    /// <exception cref="ArgumentNullException"><paramref name="connectionFactory"/> が <see langword="null"/> です。</exception>
    private static ResolvedDatabaseSettings CreateDatabase(Func<DbConnection> connectionFactory, Action<ExecuteSqlDatabaseOptions>? configure)
    {
        if (connectionFactory is null)
        {
            throw new ArgumentNullException(nameof(connectionFactory));
        }

        var options = new ExecuteSqlDatabaseOptions();
        configure?.Invoke(options);

        // 登録後に options を変更されても影響を受けないよう、値をコピーして保持する。
        return new ResolvedDatabaseSettings(connectionFactory, options.TestDataDirectory, options.CommandTimeout);
    }
}
