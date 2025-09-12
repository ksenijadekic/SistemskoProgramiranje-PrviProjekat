using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;

namespace PrviProjekat
{
    public class WebServer
    {
        private readonly HttpListener listener = new HttpListener();
        private readonly string rootDir;

        public WebServer(string prefix, string rootDir)
        {
            listener.Prefixes.Add(prefix);
            this.rootDir = rootDir;
        }

        public void Start()
        {
            listener.Start();
            while (true)
            {
                var ctx = listener.GetContext();
                ThreadPool.QueueUserWorkItem(HandleRequest, ctx);
            }
        }

        private void HandleRequest(object state)
        {
            var ctx = (HttpListenerContext)state;
            var req = ctx.Request;
            var res = ctx.Response;

            string fileName = req.Url.AbsolutePath.TrimStart('/');
            string filePath = Path.Combine(rootDir, fileName);

            if (!File.Exists(filePath))
            {
                Respond(res, 404, "Fajl ne postoji.");
                return;
            }

            string ext = Path.GetExtension(filePath).ToLower();
            if (ext == ".txt")
            {
                // TXT → prikaži tekst
                string text = File.ReadAllText(filePath, Encoding.UTF8);

                // napravi .bin sa brojevima
                byte[] bytes = Encoding.UTF8.GetBytes(text);
                string numbers = string.Join(" ", bytes);
                File.WriteAllText(Path.ChangeExtension(filePath, ".bin"), numbers);

                Respond(res, 200, text);
            }
            else if (ext == ".bin")
            {
                // BIN → prikaži brojeve
                string numbers = File.ReadAllText(filePath).Trim();

                // pretvori brojeve u tekst
                var parts = numbers.Split(new[] { ' ', '\r', '\n', '\t' },
                                          StringSplitOptions.RemoveEmptyEntries);
                byte[] bytes = parts.Select(byte.Parse).ToArray();
                string text = Encoding.UTF8.GetString(bytes);

                File.WriteAllText(Path.ChangeExtension(filePath, ".txt"), text);

                Respond(res, 200, numbers);
            }
            else
            {
                Respond(res, 400, "Dozvoljeni su samo .txt i .bin fajlovi.");
            }
        }

        private void Respond(HttpListenerResponse res, int code, string body)
        {
            byte[] buf = Encoding.UTF8.GetBytes(body);
            res.StatusCode = code;
            res.ContentType = "text/plain; charset=utf-8";
            res.OutputStream.Write(buf, 0, buf.Length);
            res.OutputStream.Close();
        }
    }
}
