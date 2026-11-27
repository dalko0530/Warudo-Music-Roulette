using Microsoft.Data.Sqlite;

namespace DonationRoulette;

public sealed class Store : IDisposable
{
    private readonly SqliteConnection connection;
    public Store(string path)
    {
        connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path }.ToString());
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            PRAGMA journal_mode=WAL;
            PRAGMA synchronous=FULL;
            CREATE TABLE IF NOT EXISTS donations(
              platform TEXT NOT NULL,event_id TEXT NOT NULL,nickname TEXT NOT NULL,
              amount INTEGER NOT NULL CHECK(amount>=0),unit TEXT NOT NULL,
              is_test INTEGER NOT NULL,received_at TEXT NOT NULL,
              PRIMARY KEY(platform,event_id));
            CREATE TABLE IF NOT EXISTS audit(id INTEGER PRIMARY KEY,kind TEXT NOT NULL,created_at TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS settings(key TEXT PRIMARY KEY,value TEXT NOT NULL);
            """;
        command.ExecuteNonQuery();
    }
    public bool Receive(string platform,string id,string nickname,long amount,string unit,bool test)
    {
        if (string.IsNullOrWhiteSpace(platform) || string.IsNullOrWhiteSpace(id) || amount < 0) throw new ArgumentException("Invalid donation");
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "INSERT INTO donations VALUES($p,$id,$n,$a,$u,$t,$at) ON CONFLICT(platform,event_id) DO NOTHING";
        command.Parameters.AddWithValue("$p",platform); command.Parameters.AddWithValue("$id",id);
        command.Parameters.AddWithValue("$n",nickname); command.Parameters.AddWithValue("$a",amount);
        command.Parameters.AddWithValue("$u",unit); command.Parameters.AddWithValue("$t",test?1:0);
        command.Parameters.AddWithValue("$at",DateTimeOffset.UtcNow.ToString("O"));
        var inserted = command.ExecuteNonQuery() == 1;
        transaction.Commit(); return inserted;
    }
    public void SetEmergency()
    {
        using var command = connection.CreateCommand();
        command.CommandText = "INSERT INTO settings VALUES('emergency','true') ON CONFLICT(key) DO UPDATE SET value='true'";
        command.ExecuteNonQuery();
    }
    public void Dispose() => connection.Dispose();
}
