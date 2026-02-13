using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

public class CurrencyServerCore
{
    public int MaxClients { get; set; }   
    public int MaxReqPerSession { get; set; }  
    public TimeSpan Cooldown { get; private set; }

    private int _activeClients = 0;

    private readonly ConcurrentDictionary<string, string> _users =
        new ConcurrentDictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    private readonly ConcurrentDictionary<string, DateTimeOffset> _blockedUntil =
        new ConcurrentDictionary<string, DateTimeOffset>(StringComparer.OrdinalIgnoreCase);

    private readonly Dictionary<string, decimal> _toUsd =
        new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
        {
            { "USD", 1.0m },
            { "EUR", 1.09m },
            { "UAH", 0.027m },
            { "GBP", 1.27m },
            { "PLN", 0.25m }
        };

    private readonly object _logLock = new object();
    private readonly string _logFile = "server.log";

    public CurrencyServerCore(int maxClients, int maxReqPerSession, TimeSpan cooldown)
    {
        MaxClients = maxClients;
        MaxReqPerSession = maxReqPerSession;
        Cooldown = cooldown;
    }


    public void AddUser(string login, string pass) { _users[login] = pass; }
    public void RemoveUser(string login)
    {
        string tmp;
        _users.TryRemove(login, out tmp);
    }

    public IReadOnlyList<string> ListUsers()
    {
        return _users.Keys.OrderBy(x => x).ToList();
    }

    public async Task HandleClientAsync(TcpClient client)
    {

        int now = Interlocked.Increment(ref _activeClients);
        if (now > MaxClients)
        {
            Interlocked.Decrement(ref _activeClients);
            await SendAndCloseAsync(client, "BUSY Server is overloaded. Try later.");
            return;
        }

        string remote = (client.Client.RemoteEndPoint != null)
            ? client.Client.RemoteEndPoint.ToString()
            : "unknown";

        DateTimeOffset connectedAt = DateTimeOffset.Now;
        Log("CONNECT " + remote + " at " + connectedAt.ToString("O"));

        string user = null;
        int reqCount = 0;

        try
        {
            using (client)
            using (NetworkStream stream = client.GetStream())
            using (StreamReader reader = new StreamReader(stream, Encoding.UTF8))
            using (StreamWriter writer = new StreamWriter(stream, Encoding.UTF8) { AutoFlush = true })
            {
                await writer.WriteLineAsync("WELCOME Use: AUTH <login> <pass>");

                while (true)
                {
                    string line = await reader.ReadLineAsync();
                    if (line == null) break;

                    line = line.Trim();
                    if (line.Length == 0) continue;

                    if (string.Equals(line, "QUIT", StringComparison.OrdinalIgnoreCase))
                    {
                        await writer.WriteLineAsync("BYE");
                        break;
                    }


                    if (user == null)
                    {
                        if (!line.StartsWith("AUTH ", StringComparison.OrdinalIgnoreCase))
                        {
                            await writer.WriteLineAsync("ERR Please AUTH first");
                            continue;
                        }

                        string[] p = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                        if (p.Length < 3)
                        {
                            await writer.WriteLineAsync("ERR AUTH format: AUTH <login> <pass>");
                            continue;
                        }

                        string login = p[1];
                        string pass = p[2];

                        string realPass;
                        if (!_users.TryGetValue(login, out realPass) || realPass != pass)
                        {
                            Log("AUTH_FAIL remote=" + remote + " login=" + login);
                            await writer.WriteLineAsync("ERR AUTH invalid");
                            break;
                        }

                        DateTimeOffset until;
                        if (_blockedUntil.TryGetValue(login, out until) && until > DateTimeOffset.Now)
                        {
                            int sec = (int)Math.Ceiling((until - DateTimeOffset.Now).TotalSeconds);
                            await writer.WriteLineAsync("ERR BLOCKED Try again in " + sec + " seconds");
                            Log("AUTH_BLOCKED user=" + login + " remaining=" + sec + "s");
                            break;
                        }

                        user = login;
                        reqCount = 0;

                        Log("AUTH_OK remote=" + remote + " user=" + user);
                        await writer.WriteLineAsync("OK AUTH");
                        continue;
                    }

                    reqCount++;
                    if (reqCount > MaxReqPerSession)
                    {
                        _blockedUntil[user] = DateTimeOffset.Now.Add(Cooldown);
                        await writer.WriteLineAsync("ERR LIMIT Reached " + MaxReqPerSession +
                            ". Next session in " + (int)Cooldown.TotalSeconds + " seconds.");
                        Log("LIMIT_HIT user=" + user + " remote=" + remote);
                        break;
                    }

                    string[] parts = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    if (parts.Length != 2)
                    {
                        await writer.WriteLineAsync("ERR формат: <FROM> <TO> (наприклад USD EUR)");
                        continue;
                    }

                    string from = parts[0].ToUpperInvariant();
                    string to = parts[1].ToUpperInvariant();

                    decimal rate;
                    if (!TryGetRate(from, to, out rate))
                    {
                        await writer.WriteLineAsync("ERR Unknown currency");
                        Log("RATE_FAIL user=" + user + " " + from + "->" + to);
                        continue;
                    }

                    Log("RATE user=" + user + " " + from + "->" + to + " = " + rate.ToString("0.########"));
                    await writer.WriteLineAsync(rate.ToString("0.########"));
                }
            }
        }
        catch (Exception ex)
        {
            Log("ERROR remote=" + remote + " user=" + (user ?? "?") + " ex=" + ex.Message);
        }
        finally
        {
            DateTimeOffset disconnectedAt = DateTimeOffset.Now;
            Log("DISCONNECT " + remote + " user=" + (user ?? "?") + " at " + disconnectedAt.ToString("O"));
            Interlocked.Decrement(ref _activeClients);
        }
    }

    private bool TryGetRate(string from, string to, out decimal rate)
    {
        rate = 0m;

        decimal fromToUsd, toToUsd;
        if (!_toUsd.TryGetValue(from, out fromToUsd)) return false;
        if (!_toUsd.TryGetValue(to, out toToUsd)) return false;


        rate = fromToUsd / toToUsd;
        return true;
    }

    private async Task SendAndCloseAsync(TcpClient client, string msg)
    {
        try
        {
            using (client)
            using (NetworkStream stream = client.GetStream())
            using (StreamWriter writer = new StreamWriter(stream, Encoding.UTF8) { AutoFlush = true })
            {
                await writer.WriteLineAsync(msg);
            }
        }
        catch { }
    }

    private void Log(string text)
    {
        string line = DateTimeOffset.Now.ToString("O") + " " + text;
        Console.WriteLine(line);

        lock (_logLock)
        {
            File.AppendAllText(_logFile, line + Environment.NewLine);
        }
    }
}
