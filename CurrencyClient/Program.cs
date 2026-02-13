using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Threading.Tasks;

class Program
{
    static async Task Main()
    {
        Console.OutputEncoding = Encoding.UTF8;

        CurrencyClientCore core = new CurrencyClientCore("127.0.0.1", 9000);

        await core.ConnectAsync();
        Console.WriteLine(await core.ReadLineAsync()); 

        Console.Write("Login: ");
        string login = Console.ReadLine() ?? "";

        Console.Write("Password: ");
        string pass = ReadPassword();

        string auth = await core.AuthAsync(login, pass);
        Console.WriteLine(auth);
        if (!auth.StartsWith("OK")) return;

        Console.WriteLine("Пиши пари валют: USD EUR (або quit)");

        while (true)
        {
            Console.Write("> ");
            string line = Console.ReadLine();
            if (string.IsNullOrWhiteSpace(line)) continue;

            if (string.Equals(line, "quit", StringComparison.OrdinalIgnoreCase))
            {
                await core.SendAsync("QUIT");
                Console.WriteLine(await core.ReadLineAsync());
                break;
            }

            await core.SendAsync(line);
            string resp = await core.ReadLineAsync();


            decimal rate;
            if (decimal.TryParse(resp, NumberStyles.Any, CultureInfo.InvariantCulture, out rate))
            {
                string[] p = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (p.Length == 2)
                    Console.WriteLine("1 " + p[0].ToUpperInvariant() + " = " + resp + " " + p[1].ToUpperInvariant());
                else
                    Console.WriteLine(resp);
            }
            else
            {
                Console.WriteLine(resp);
            }
        }

        await core.DisposeAsync();
    }

    static string ReadPassword()
    {
        List<char> buf = new List<char>();
        while (true)
        {
            ConsoleKeyInfo key = Console.ReadKey(intercept: true);
            if (key.Key == ConsoleKey.Enter)
            {
                Console.WriteLine();
                break;
            }
            if (key.Key == ConsoleKey.Backspace)
            {
                if (buf.Count > 0)
                {
                    buf.RemoveAt(buf.Count - 1);
                    Console.Write("\b \b");
                }
                continue;
            }

            buf.Add(key.KeyChar);
            Console.Write("*");
        }
        return new string(buf.ToArray());
    }
}
