namespace Maris.Data.Testing.Xunit;

/// <summary>
///  <see cref="ExecuteSqlSettings.AddDefaultDatabase(Func{System.Data.Common.DbConnection}, Action{ExecuteSqlDatabaseOptions}?)"/>
///  または
///  <see cref="ExecuteSqlSettings.AddDatabase(string, Func{System.Data.Common.DbConnection}, Action{ExecuteSqlDatabaseOptions}?)"/>
///  で登録するデータベースごとの設定です。
/// </summary>
/// <remarks>
///  設定しなかった項目には、ライブラリの既定値を使用します。
///  ほかのデータベースに設定した値は引き継ぎません。
/// </remarks>
public sealed class ExecuteSqlDatabaseOptions
{
    private string testDataDirectory = ExecuteSqlSettings.DefaultTestDataDirectory;
    private int? commandTimeout;

    /// <summary>
    ///  このデータベースで実行する SQL ファイルの、相対パスの基準となるフォルダーを取得または設定します。
    ///  既定値は <see cref="ExecuteSqlSettings.DefaultTestDataDirectory"/> です。
    /// </summary>
    /// <remarks>
    ///  相対パスを設定した場合は、カレントディレクトリではなく出力フォルダー（ <see cref="AppContext.BaseDirectory"/> ）を基準に解決します。
    ///  取得される値は、常に解決後の絶対パスです。
    /// </remarks>
    /// <exception cref="ArgumentException">設定する値が <see langword="null"/> 、空白、またはパスとして無効です。</exception>
    public string TestDataDirectory
    {
        get
        {
            return this.testDataDirectory;
        }

        set
        {
            this.testDataDirectory = ExecuteSqlSettings.ResolveTestDataDirectory(value);
        }
    }

    /// <summary>
    ///  このデータベースで SQL ファイルを実行するコマンドのタイムアウト時間（秒）を取得または設定します。
    ///  既定値は <see langword="null"/> です。
    /// </summary>
    /// <remarks>
    ///  <see langword="null"/> の場合は、 ADO.NET プロバイダーの既定値（ SqlClient の場合は 30 秒）を使用します。
    ///  0 を設定した場合の動作はプロバイダーに依存します（ SqlClient の場合は無制限）。
    ///  大量のテストデータを投入する SQL ファイルを実行する場合は、必要に応じて大きな値を設定してください。
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">設定する値が負の値です。</exception>
    public int? CommandTimeout
    {
        get
        {
            return this.commandTimeout;
        }

        set
        {
            ExecuteSqlSettings.ValidateCommandTimeout(value);
            this.commandTimeout = value;
        }
    }
}
