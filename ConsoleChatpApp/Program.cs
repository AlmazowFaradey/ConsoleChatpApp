using System.Net;
using System.Net.Sockets;
using System.Text;

namespace ChatServer
{
    class Program
    {
        private static readonly List<ClientInfo> clients = new();
        private static readonly object clientsLock = new();

        static async Task Main()
        {
            var listener = new TcpListener(IPAddress.Any, 5000);
            listener.Start();
            Console.WriteLine("Сервер чата запущен на порту 5000...");

            while (true)
            {
                TcpClient tcpClient = await listener.AcceptTcpClientAsync();
                _ = HandleClientAsync(tcpClient);
            }
        }

        private static async Task HandleClientAsync(TcpClient tcpClient)
        {
            string? clientName = null;
            StreamReader? reader = null;
            StreamWriter? writer = null;
            try
            {
                NetworkStream stream = tcpClient.GetStream();
                reader = new StreamReader(stream, Encoding.UTF8);
                writer = new StreamWriter(stream, Encoding.UTF8) { AutoFlush = true };

                string? nameLine = await reader.ReadLineAsync();
                if (string.IsNullOrWhiteSpace(nameLine))
                {
                    await writer.WriteLineAsync("Имя не может быть пустым. Отключение.");
                    tcpClient.Close();
                    return;
                }
                clientName = nameLine.Trim();

                var clientInfo = new ClientInfo(tcpClient, reader, writer, clientName);
                lock (clientsLock)
                {
                    clients.Add(clientInfo);
                }
                Console.WriteLine($"Подключился: {clientName}");
                await BroadcastAsync($"Пользователь {clientName} присоединился к чату", null);

                while (true)
                {
                    string? line = await reader.ReadLineAsync();
                    if (line == null) break;
                    Console.WriteLine($"{clientName}: {line}");
                    await BroadcastAsync($"{clientName}: {line}", clientInfo);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Ошибка у клиента {clientName ?? "неизвестно"}: {ex.Message}");
            }
            finally
            {
                if (clientName != null)
                {
                    ClientInfo? removed = null;
                    lock (clientsLock)
                    {
                        var c = clients.Find(x => x.Name == clientName);
                        if (c != null)
                        {
                            clients.Remove(c);
                            removed = c;
                        }
                    }
                    if (removed != null)
                    {
                        Console.WriteLine($"Отключился: {clientName}");
                        await BroadcastAsync($"Пользователь {clientName} покинул чат", null);
                    }
                }
                reader?.Dispose();
                writer?.Dispose();
                tcpClient.Close();
            }
        }

        private static async Task BroadcastAsync(string message, ClientInfo? exclude)
        {
            List<ClientInfo> recipients;
            lock (clientsLock)
            {
                recipients = new List<ClientInfo>(clients);
            }

            foreach (var client in recipients)
            {
                if (client == exclude) continue;
                try
                {
                    await client.Writer.WriteLineAsync(message);
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Не удалось отправить {client.Name}: {ex.Message}");
                    lock (clientsLock)
                    {
                        clients.Remove(client);
                    }
                    client.TcpClient.Close();
                }
            }
        }

        private class ClientInfo
        {
            public TcpClient TcpClient { get; }
            public StreamReader Reader { get; }
            public StreamWriter Writer { get; }
            public string Name { get; }

            public ClientInfo(TcpClient tcpClient, StreamReader reader, StreamWriter writer, string name)
            {
                TcpClient = tcpClient;
                Reader = reader;
                Writer = writer;
                Name = name;
            }
        }
    }
}