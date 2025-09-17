using System;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using System.Collections.Concurrent;

namespace PrviProjekat
{
    public class WebServer
    {
        private readonly HttpListener listener = new HttpListener();
        private readonly string rootDir;
        private readonly ConcurrentDictionary<string, CacheEntry> cache = new ConcurrentDictionary<string, CacheEntry>();
        private readonly ConcurrentDictionary<string, object> fileLocks = new ConcurrentDictionary<string, object>(StringComparer.OrdinalIgnoreCase);

        private class CacheEntry
        {
            public int StatusCode;
            public string ContentType;
            public byte[] Body;
        }

        public WebServer(string prefix, string rootDir)
        {
            listener.Prefixes.Add(prefix);
            this.rootDir = rootDir;
        }

        public void Start()
        {
            listener.Start();
            Console.WriteLine("Server je pokrenut i čeka zahteve...");
            while (true)
            {
                HttpListenerContext ctx = listener.GetContext();
                ThreadPool.QueueUserWorkItem(HandleRequest, ctx);
            }
        }

        private void HandleRequest(object state)
        {
            HttpListenerContext ctx = (HttpListenerContext)state;
            HttpListenerRequest req = ctx.Request;
            HttpListenerResponse res = ctx.Response;

            try
            {
                Console.WriteLine("Primljen zahtev: " + (req.HttpMethod == null ? "" : req.HttpMethod) + " " + (req.Url == null ? "" : req.Url.PathAndQuery));

                if (req.HttpMethod == null || !req.HttpMethod.Equals("GET", StringComparison.OrdinalIgnoreCase))
                {
                    Console.WriteLine("Odbijeno: dozvoljena je samo GET metoda");
                    Respond(res, 405, "Samo GET metoda je dozvoljena.");
                    return;
                }

                string cacheKey = req.Url == null ? "/" : req.Url.PathAndQuery;
                if (cacheKey == null) cacheKey = "/";
                cacheKey = cacheKey.ToLowerInvariant();

                CacheEntry cached;
                if (cache.TryGetValue(cacheKey, out cached))
                {
                    Console.WriteLine("Keš: vraćen ranije pripremljeni odgovor za " + cacheKey);
                    WriteResponse(res, cached.StatusCode, cached.ContentType, cached.Body);
                    return;
                }

                string fileName = req.Url.AbsolutePath;
                if (fileName == null) fileName = "";
                fileName = Uri.UnescapeDataString(fileName).TrimStart('/');

                if (fileName.Length == 0)
                {
                    Console.WriteLine("Greška: prazan naziv fajla u URL-u");
                    Respond(res, 400, "Navedi naziv fajla u URL-u (npr. /test.txt).");
                    return;
                }

                string filePath = Path.Combine(rootDir, fileName);
                if (!File.Exists(filePath))
                {
                    string targetName = Path.GetFileName(fileName);
                    string[] files = Directory.GetFiles(rootDir, targetName, SearchOption.AllDirectories);
                    if (files.Length > 0) filePath = files[0];
                }

                if (!File.Exists(filePath))
                {
                    Console.WriteLine("Nije pronađen fajl: " + fileName);
                    Respond(res, 404, "Fajl ne postoji.");
                    return;
                }

                string ext = Path.GetExtension(filePath).ToLowerInvariant();
                object fileLock;
                if (!fileLocks.TryGetValue(filePath, out fileLock))
                {
                    fileLock = new object();
                    fileLocks[filePath] = fileLock;
                }

                int status = 200;
                string contentType = "text/plain; charset=utf-8";
                byte[] body = new byte[0];

                lock (fileLock)
                {
                    if (ext == ".txt")
                    {
                        string text = File.ReadAllText(filePath, Encoding.UTF8);
                        byte[] bytes = Encoding.UTF8.GetBytes(text);
                        string numbers = BytesToDecimalString(bytes);
                        string binPath = Path.ChangeExtension(filePath, ".bin");
                        File.WriteAllText(binPath, numbers, Encoding.UTF8);
                        body = Encoding.UTF8.GetBytes(text);
                        Console.WriteLine("Obrada: TXT -> BIN napravljeno " + Path.GetFileName(binPath) + " (bajtova: " + bytes.Length + ")");
                    }
                    else if (ext == ".bin")
                    {
                        string numbers = File.ReadAllText(filePath, Encoding.UTF8);
                        byte[] bytes = ParseDecimalBytes(numbers);
                        string text = Encoding.UTF8.GetString(bytes);
                        string txtPath = Path.ChangeExtension(filePath, ".txt");
                        File.WriteAllText(txtPath, text, Encoding.UTF8);
                        body = Encoding.UTF8.GetBytes(numbers);
                        Console.WriteLine("Obrada: BIN -> TXT napravljeno " + Path.GetFileName(txtPath) + " (bajtova: " + bytes.Length + ")");
                    }
                    else
                    {
                        Console.WriteLine("Greška: nedozvoljena ekstenzija " + ext);
                        Respond(res, 400, "Dozvoljeni su samo .txt i .bin fajlovi.");
                        return;
                    }
                }

                CacheEntry entry = new CacheEntry();
                entry.StatusCode = status;
                entry.ContentType = contentType;
                entry.Body = body;
                cache[cacheKey] = entry;

                WriteResponse(res, status, contentType, body);
                Console.WriteLine("Završeno: odgovor poslat klijentu");
            }
            catch (Exception ex)
            {
                Console.WriteLine("Greška u obradi zahteva: " + ex.Message);
                try { Respond(res, 500, "Greška na serveru."); } catch { }
            }
        }

        private string BytesToDecimalString(byte[] bytes)
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < bytes.Length; i++)
            {
                sb.Append((int)bytes[i]);
                if (i + 1 < bytes.Length) sb.Append(' ');
            }
            return sb.ToString();
        }

        private byte[] ParseDecimalBytes(string numbers)
        {
            string s = numbers == null ? "" : numbers.Trim();
            if (s.Length == 0) return new byte[0];
            string[] parts = s.Split(new char[] { ' ', '\t', '\r', '\n', ';', ',' }, StringSplitOptions.RemoveEmptyEntries);
            byte[] bytes = new byte[parts.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                int v = int.Parse(parts[i]);
                if (v < 0) v = 0;
                if (v > 255) v = 255;
                bytes[i] = (byte)v;
            }
            return bytes;
        }

        private void Respond(HttpListenerResponse res, int code, string body)
        {
            byte[] buf = Encoding.UTF8.GetBytes(body == null ? "" : body);
            WriteResponse(res, code, "text/plain; charset=utf-8", buf);
        }

        private void WriteResponse(HttpListenerResponse res, int code, string contentType, byte[] body)
        {
            res.StatusCode = code;
            res.ContentType = contentType == null ? "text/plain; charset=utf-8" : contentType;
            if (body != null && body.Length > 0)
            {
                res.ContentLength64 = body.Length;
                res.OutputStream.Write(body, 0, body.Length);
            }
            res.OutputStream.Close();
        }
    }
}
