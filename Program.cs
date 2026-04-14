using System;
using System.IO;
using System.Xml.Linq;
using System.Threading;
using System.Diagnostics;
using System.Data.SqlTypes;
using System.Security.Cryptography;
using Microsoft.Data.SqlClient;

class Program
{
    static string rootPath = @"D:\project\c# oops\oops\XMLToDataBase\XMLToDataBase\Input";
    static string inputFolder = Path.Combine(rootPath, "Input");
    static string archiveFolder = Path.Combine(rootPath, "Archive");
    static string errorFolder = Path.Combine(rootPath, "Error");
    static string logFolder = Path.Combine(rootPath, "Logs");

    static string connectionString ="Data Source=localhost;Initial Catalog=XmlToDataBase;Integrated Security=True;TrustServerCertificate=True";

    static void Main()
    {
        Console.WriteLine(" Xml Processor Started.... ");

        Directory.CreateDirectory(inputFolder);
        Directory.CreateDirectory(archiveFolder);
        Directory.CreateDirectory(errorFolder);
        Directory.CreateDirectory(logFolder);

        FileSystemWatcher watcher = new FileSystemWatcher(inputFolder, "*.xml");
        watcher.Created += (s, e) =>
        {
            Thread.Sleep(1000); // Wait for file to be fully written
            ProcessFileSafe(e.FullPath);
        };
        watcher.EnableRaisingEvents = true;
        Console.WriteLine("watcing folder:" + inputFolder);
        Console.ReadLine();

    }
    static void ProcessFileSafe(string filePath)
    {
        try
        {
            ProcessFile(filePath);

            MoveFile(filePath, archiveFolder);
            Log("SUCCESS", filePath);

            Console.WriteLine($"Processed: {filePath}");
        }
        catch (Exception ex)
        {
            MoveFile(filePath, errorFolder);

            Log("ERROR: " + ex.Message, filePath);
            LogErrorToDatabase(filePath, ex);

            Console.WriteLine($"Failed: {filePath}");
        }
    }
    static void ProcessFile(string filePath)
    {
        XDocument doc = XDocument.Load(filePath);

        //Validate r oot
        if (doc.Root.Name != "catalog")
        {
            throw new Exception("Invalid XML: Root must be <catalog>");
        }

        var books = doc.Descendants("book");

        //  Validate data existence
        if (!books.Any())
        {
            throw new Exception("Invalid XML: No <book> elements found");
        }

        foreach (var book in books)
        {
            string id = book.Attribute("id")?.Value ?? "";

            string title = book.Element("title")?.Value;
            if (string.IsNullOrEmpty(title))
                throw new Exception("Missing title");

            decimal price;
            if (!decimal.TryParse(book.Element("price")?.Value, out price))
                throw new Exception("Invalid price");

            string author = book.Element("author")?.Value ?? "";
            string genre = book.Element("genre")?.Value ?? "";
            DateTime publishDate = Convert.ToDateTime(book.Element("publish_date")?.Value ?? DateTime.Now.ToString());
            string description = book.Element("description")?.Value ?? "";

            InsertBook(id, author, title, genre, price, publishDate, description);
        }
    }
    static void InsertBook(string id, string author, string title, string genre,
        decimal price, DateTime publishDate, string descriptiom)
    {
        using SqlConnection con = new SqlConnection(connectionString);
        using SqlCommand cmd = new SqlCommand("InsertBook", con);

        cmd.CommandType = System.Data.CommandType.StoredProcedure;
        
        cmd.Parameters.AddWithValue("@Id", id);
        cmd.Parameters.AddWithValue("@Author", author);
        cmd.Parameters.AddWithValue("@Title", title);
        cmd.Parameters.AddWithValue("@Genre", genre);
        cmd.Parameters.AddWithValue("@Price", price);
        cmd.Parameters.AddWithValue("@PublishDate", publishDate);
        cmd.Parameters.AddWithValue("@Description", descriptiom);

        con.Open();
        cmd.ExecuteNonQuery();
    }
    static void LogErrorToDatabase(string filePath, Exception ex)
    {
        using SqlConnection con = new SqlConnection(connectionString);
        using SqlCommand cmd = new SqlCommand("InsertErrorLog", con);

        cmd.CommandType = System.Data.CommandType.StoredProcedure;

        string xmlContent = File.Exists(filePath) ? File.ReadAllText(filePath) : "";

        cmd.Parameters.AddWithValue("@FileName", Path.GetFileName(filePath));
        cmd.Parameters.AddWithValue("@ErrorMessage", ex.Message);
        cmd.Parameters.AddWithValue("@StackTrace", ex.StackTrace ?? "");
        cmd.Parameters.AddWithValue("@Source", ex.Source ?? "");
        cmd.Parameters.AddWithValue("@InnerException", ex.InnerException?.Message ?? "");
        cmd.Parameters.AddWithValue("@XmlData", xmlContent);

        con.Open();
        cmd.ExecuteNonQuery();
    }
    static void MoveFile(string filePath, string destinationFolder)
    {
        string fileName = Path.GetFileName(filePath);
        string destPath = Path.Combine(destinationFolder, fileName);
        if (File.Exists(destPath))
            File.Delete(destPath);
        File.Move(filePath, destPath);
    }
    static void Log(string message, string filePath)
    {
        string logFile = Path.Combine(logFolder, $"log_{DateTime.Now:yyyyMMdd}.txt");
        string logMessage = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} - {message}: {filePath}";
        File.AppendAllText(logFile, logMessage + Environment.NewLine);
    }
}