using System;
using System.IO;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Threading;
using cAlgo.API;

namespace cAlgo.Robots
{
    [Robot(TimeZone = TimeZones.UTC, AccessRights = AccessRights.FullAccess)]
    public class VWAP_JSON_PARSER_BOX : Robot
    {
        private HttpListener _listener;
        private Thread _thread;
        private bool _running;

        private string _rawJson = "NO DATA YET";

        private double _ger_vwap, _ger_top1, _ger_bot1, _ger_top2, _ger_bot2;
        private double _eur_vwap, _eur_top1, _eur_bot1, _eur_top2, _eur_bot2;

        private DateTime _lastUpdate = DateTime.MinValue;

        //private string _filePath;
        private string _gerFilePath;
        private string _eurFilePath;
        private DateTime _lastLoggedTime = DateTime.MinValue;

private void SetupFileWriter()
{
    string documentsPath = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
    string folderPath = Path.Combine(documentsPath, "cTrader_VWAP_Logs");

    if (!Directory.Exists(folderPath))
        Directory.CreateDirectory(folderPath);

    _gerFilePath = Path.Combine(folderPath, "GER40_VWAP_Data.csv");
    _eurFilePath = Path.Combine(folderPath, "EURUSD_VWAP_Data.csv");

    if (!System.IO.File.Exists(_gerFilePath))
        System.IO.File.WriteAllText(_gerFilePath, "Timestamp,VWAP,Top1,Bot1,Top2,Bot2\n");

    if (!System.IO.File.Exists(_eurFilePath))
        System.IO.File.WriteAllText(_eurFilePath, "Timestamp,VWAP,Top1,Bot1,Top2,Bot2\n");
}

        protected override void OnStart()
        {
            _running = true;

            _listener = new HttpListener();
            _listener.Prefixes.Add("http://127.0.0.1:8081/");
            _listener.Start();

            _thread = new Thread(ListenLoop);
            _thread.Start();

            Print("VWAP PARSER BOX ONLINE");
            SetupFileWriter();
        }
private void AppendDataToLog()
{
    try
    {
        string timestamp = Server.Time.ToString("yyyy-MM-dd HH:mm:ss");

        // GER40 line
        string gerLine =
            $"{timestamp},{_ger_vwap},{_ger_top1},{_ger_bot1},{_ger_top2},{_ger_bot2}\n";

        // EURUSD line
        string eurLine =
            $"{timestamp},{_eur_vwap},{_eur_top1},{_eur_bot1},{_eur_top2},{_eur_bot2}\n";

        System.IO.File.AppendAllText(_gerFilePath, gerLine);
        System.IO.File.AppendAllText(_eurFilePath, eurLine);
    }
    catch (Exception ex)
    {
        Print("LOG ERROR: " + ex.Message);
    }
}        private void ListenLoop()
        {
            while (_running)
            {
                try
                {
                    var ctx = _listener.GetContext();

                    using var reader = new StreamReader(ctx.Request.InputStream, ctx.Request.ContentEncoding);
                    string json = reader.ReadToEnd();

                    _rawJson = json;
                    _lastUpdate = Server.Time;

                    Parse(json);

                    byte[] ok = Encoding.UTF8.GetBytes("OK");
                    ctx.Response.OutputStream.Write(ok, 0, ok.Length);
                    ctx.Response.Close();
                }
                catch (Exception ex)
                {
                    Print("LISTENER ERROR: " + ex.Message);
                }
            }
        }

        // ---------------- PARSER ----------------
        private void Parse(string json)
        {
            try
            {
                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;

                var ger = root.GetProperty("GER40");
                var eur = root.GetProperty("EURUSD");

                _ger_vwap = ger.GetProperty("VWAP").GetDouble();
                _ger_top1 = ger.GetProperty("TOP1").GetDouble();
                _ger_bot1 = ger.GetProperty("BOT1").GetDouble();
                _ger_top2 = ger.GetProperty("TOP2").GetDouble();
                _ger_bot2 = ger.GetProperty("BOT2").GetDouble();

                _eur_vwap = eur.GetProperty("VWAP").GetDouble();
                _eur_top1 = eur.GetProperty("TOP1").GetDouble();
                _eur_bot1 = eur.GetProperty("BOT1").GetDouble();
                _eur_top2 = eur.GetProperty("TOP2").GetDouble();
                _eur_bot2 = eur.GetProperty("BOT2").GetDouble();
            }
            catch (Exception ex)
            {
                Print("PARSE ERROR: " + ex.Message);
            }
        }

        // ---------------- UI ----------------
        protected override void OnTick()
        {
            string status =
                "📡 VWAP LIVE PARSER\n\n" +
                $"LAST UPDATE: {(_lastUpdate == DateTime.MinValue ? "NEVER" : _lastUpdate.ToString("HH:mm:ss"))}\n\n" +

                "=== GER40 ===\n" +
                $"VWAP: {_ger_vwap}\n" +
                $"TOP1: {_ger_top1}\n" +
                $"BOT1: {_ger_bot1}\n" +
                $"TOP2: {_ger_top2}\n" +
                $"BOT2: {_ger_bot2}\n\n" +


                "=== EURUSD ===\n" +
                $"VWAP: {_eur_vwap}\n" +
                $"TOP1: {_eur_top1}\n" +
                $"BOT1: {_eur_bot1}\n\n" +

                "=== RAW JSON ===\n" +
                _rawJson;

            Chart.DrawStaticText(
                "VWAP_BOX",
                status,
                VerticalAlignment.Top,
                HorizontalAlignment.Left,
                Color.White
            );
            if ((Server.Time - _lastLoggedTime).TotalSeconds > 1)
            {
                AppendDataToLog();
                _lastLoggedTime = Server.Time;
            }
        }

        protected override void OnStop()
        {
            _running = false;
            _listener?.Close();
        }
    }
}