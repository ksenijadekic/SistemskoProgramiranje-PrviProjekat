using System;
using System.IO;

namespace PrviProjekat
{
    internal static class Program
    {
        static void Main()
        {
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            string rootDir = Path.GetFullPath(Path.Combine(baseDir, "..", "..", "files"));

            Directory.CreateDirectory(rootDir);

            Console.WriteLine("Adresa: http://localhost:5050/");
            Console.WriteLine("Folder fajlova: " + rootDir);

            WebServer server = new WebServer("http://localhost:5050/", rootDir);
            server.Start();
        }
    }
}
