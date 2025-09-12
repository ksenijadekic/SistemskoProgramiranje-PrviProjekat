using System;
using System.IO;

namespace PrviProjekat
{
    internal static class Program
    {
        static void Main()
        {
            string rootDir = Path.Combine(
            Directory.GetParent(AppDomain.CurrentDomain.BaseDirectory).Parent.Parent.FullName,
            "files"
            );

            Directory.CreateDirectory(rootDir);

            Console.WriteLine("Server pokrenut na http://localhost:5050/");
            Console.WriteLine("Root folder: " + rootDir);

            var server = new WebServer("http://localhost:5050/", rootDir);
            server.Start();
        }
    }
}
