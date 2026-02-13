using System;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

public class CurrencyClientCore
{
    private readonly string _host;
    private readonly int _port;

    private TcpClient _client;
    private StreamReader _reader;
    private StreamWriter _writer;

    public CurrencyClientCore(string host, int port)
    {
        _host = host;
        _port = port;
    }

    public async Task ConnectAsync()
    {
        _client = new TcpClient();
        await _client.ConnectAsync(_host, _port);

        NetworkStream stream = _client.GetStream();
        _reader = new StreamReader(stream, Encoding.UTF8);
        _writer = new StreamWriter(stream, Encoding.UTF8) { AutoFlush = true };
    }

    public async Task<string> AuthAsync(string login, string pass)
    {
        await SendAsync("AUTH " + login + " " + pass);
        return await ReadLineAsync();
    }

    public async Task SendAsync(string text)
    {
        if (_writer == null) throw new InvalidOperationException("Not connected");
        await _writer.WriteLineAsync(text);
    }

    public async Task<string> ReadLineAsync()
    {
        if (_reader == null) throw new InvalidOperationException("Not connected");
        string line = await _reader.ReadLineAsync();
        return line ?? "";
    }

    public Task DisposeAsync()
    {
        try
        {
            if (_writer != null)
            {
                _writer.Flush();
            }
        }
        catch { }

        if (_reader != null)
        {
            _reader.Dispose();
        }
        if (_writer != null)
        {
            _writer.Dispose();


        }
        if (_client != null)
        {
            try { 
                _client.Close();
            }
            catch { }
            _client.Dispose();
        }

        return Task.CompletedTask;
    }
}
