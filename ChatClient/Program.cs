using System.Net.Sockets;
using System.Text;

namespace ChatClient
{
    class Program
    {
        static async Task Main()
        {
            Console.Write("Введите имя: ");
            string? name = Console.ReadLine();
            if (string.IsNullOrWhiteSpace(name))
            {
                Console.WriteLine("Имя не может быть пустым.");
                return;
            }
            name = name.Trim();

            using TcpClient client = new TcpClient();
            try
            {
                await client.ConnectAsync("127.0.0.1", 5000);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Не удалось подключиться: {ex.Message}");
                return;
            }

            NetworkStream stream = client.GetStream();
            var reader = new StreamReader(stream, Encoding.UTF8);
            var writer = new StreamWriter(stream, Encoding.UTF8) { AutoFlush = true };

            await writer.WriteLineAsync(name);
            Console.WriteLine("Вы подключены к чату. Введите сообщение (или /exit для выхода):");

            Task receiveTask = Task.Run(async () =>
            {
                try
                {
                    while (true)
                    {
                        string? line = await reader.ReadLineAsync();
                        if (line == null)
                        {
                            Console.WriteLine("Сервер закрыл соединение.");
                            break;
                        }
                        Console.WriteLine(line);
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Ошибка приёма: {ex.Message}");
                }
            });

            while (true)
            {
                string? message = Console.ReadLine();
                if (message == null) break;
                if (message.Trim().Equals("/exit", StringComparison.OrdinalIgnoreCase))
                    break;
                if (string.IsNullOrWhiteSpace(message)) continue;

                try
                {
                    await writer.WriteLineAsync(message);
                    Console.WriteLine($"Вы: {message}");
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Ошибка отправки: {ex.Message}");
                    break;
                }
            }

            client.Close();
            await receiveTask;
        }
    }
}