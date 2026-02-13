using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

class Program
{
    static async Task Main()
    {
        Console.OutputEncoding = Encoding.UTF8;

        int port = 9000;

  
        int maxClients = 5;      
        int maxReqPerSession = 5;  
        TimeSpan cooldown = TimeSpan.FromMinutes(1);

        CurrencyServerCore core = new CurrencyServerCore(maxClients, maxReqPerSession, cooldown);

        core.AddUser("admin", "admin");

        TcpListener listener = new TcpListener(IPAddress.Any, port);
        listener.Start();
        Console.WriteLine("[SERVER] Started on port " + port);


        Task.Run(() => ServerConsoleUI(core));

        while (true)
        {
            TcpClient tcpClient = await listener.AcceptTcpClientAsync();

            Task.Run(() => core.HandleClientAsync(tcpClient));
        }
    }

    static void ServerConsoleUI(CurrencyServerCore core)
    {
        Console.WriteLine("Commands:");
        Console.WriteLine("  adduser <login> <pass>");
        Console.WriteLine("  deluser <login>");
        Console.WriteLine("  setmaxclients <n>");
        Console.WriteLine("  setmaxreq <n>");
        Console.WriteLine("  users");
        Console.WriteLine("  help");

        while (true)
        {
            Console.Write("> ");
            string line = Console.ReadLine();
            if (string.IsNullOrWhiteSpace(line)) continue;

            string[] p = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            string cmd = p[0].ToLowerInvariant();

            try
            {
                if (cmd == "help")
                {
                    Console.WriteLine("adduser <login> <pass> | deluser <login> | setmaxclients <n> | setmaxreq <n> | users");
                }
                else if (cmd == "users")
                {
                    foreach (string u in core.ListUsers())
                        Console.WriteLine("- " + u);
                }
                else if (cmd == "adduser" && p.Length >= 3)
                {
                    core.AddUser(p[1], p[2]);
                    Console.WriteLine("OK");
                }
                else if (cmd == "deluser" && p.Length >= 2)
                {
                    core.RemoveUser(p[1]);
                    Console.WriteLine("OK");
                }
                else if (cmd == "setmaxclients" && p.Length >= 2)
                {
                    int mc;
                    if (int.TryParse(p[1], out mc) && mc > 0)
                    {
                        core.MaxClients = mc;
                        Console.WriteLine("OK MaxClients=" + mc);
                    }
                    else Console.WriteLine("Bad number");
                }
                else if (cmd == "setmaxreq" && p.Length >= 2)
                {
                    int mr;
                    if (int.TryParse(p[1], out mr) && mr > 0)
                    {
                        core.MaxReqPerSession = mr;
                        Console.WriteLine("OK MaxReqPerSession=" + mr);
                    }
                    else Console.WriteLine("Bad number");
                }
                else
                {
                    Console.WriteLine("Unknown / bad command. Type help.");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("ERR: " + ex.Message);
            }
        }
    }
}
