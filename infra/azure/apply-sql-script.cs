#:package Microsoft.Data.SqlClient@6.1.8

// Runs a T-SQL script against an Azure SQL database as the signed-in Azure CLI user (Microsoft Entra).
//   dotnet run infra/azure/apply-sql-script.cs -- <server-fqdn> <database> <script.sql> [NAME=value ...]
// $(NAME) placeholders in the script are replaced from the NAME=value arguments, like sqlcmd -v. A line
// containing only GO separates batches.
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;

if (args.Length < 3)
{
    Console.Error.WriteLine("Usage: apply-sql-script.cs <server-fqdn> <database> <script.sql> [NAME=value ...]");
    return 2;
}

var (server, database, path) = (args[0], args[1], args[2]);
var variables = args.Skip(3)
    .Select(a => a.Split('=', 2))
    .ToDictionary(p => p[0], p => p.Length > 1 ? p[1] : string.Empty);

var script = Regex.Replace(File.ReadAllText(path), @"\$\((\w+)\)", m =>
    variables.TryGetValue(m.Groups[1].Value, out var value)
        ? value
        : throw new InvalidOperationException($"No value supplied for $({m.Groups[1].Value})."));

var connection = new SqlConnection(
    $"Server=tcp:{server},1433;Database={database};Authentication=Active Directory Default;Encrypt=True;Connect Timeout=60");
await connection.OpenAsync();

var batches = Regex.Split(script, @"^\s*GO\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase)
    .Where(b => !string.IsNullOrWhiteSpace(b));
foreach (var batch in batches)
{
    await using var command = connection.CreateCommand();
    command.CommandText = batch;
    await command.ExecuteNonQueryAsync();
}

Console.WriteLine($"Applied {Path.GetFileName(path)} to {server}/{database}.");
return 0;
