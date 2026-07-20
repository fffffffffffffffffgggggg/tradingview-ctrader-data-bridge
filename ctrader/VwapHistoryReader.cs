using System;
using System.IO;
using System.Globalization;
using System.Collections.Generic;
using cAlgo.API;
using cAlgo.API.Indicators;

namespace cAlgo.Indicators
{
    [Indicator(IsOverlay = true, TimeZone = TimeZones.UTC, AccessRights = AccessRights.FullAccess)]
    public class VWAPHistoryReader : Indicator
    {
        [Output("VWAP", LineColor = "DodgerBlue", Thickness = 2)]
        public IndicatorDataSeries VwapSeries { get; set; }

        [Output("Top 1", LineColor = "Green", LineStyle = LineStyle.Lines)]
        public IndicatorDataSeries Top1Series { get; set; }

        [Output("Bot 1", LineColor = "Green", LineStyle = LineStyle.Lines)]
        public IndicatorDataSeries Bot1Series { get; set; }

        [Output("Top 2", LineColor = "Red", LineStyle = LineStyle.Lines)]
        public IndicatorDataSeries Top2Series { get; set; }

        [Output("Bot 2", LineColor = "Red", LineStyle = LineStyle.Lines)]
        public IndicatorDataSeries Bot2Series { get; set; }

        private string _filePath;
        private Dictionary<DateTime, double[]> _logData = new Dictionary<DateTime, double[]>();
        private int _lastBarCount = 0;

        protected override void Initialize()
        {
            string documentsPath = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            string folderPath = Path.Combine(documentsPath, "cTrader_VWAP_Logs");

            _filePath = Path.Combine(folderPath, $"{SymbolName.ToUpper()}_VWAP_Data.csv");

            LoadLogFile();
        }

        public override void Calculate(int index)
        {
            if (Bars.Count != _lastBarCount)
            {
                _lastBarCount = Bars.Count;
                LoadLogFile();
            }

            DateTime barTime = Bars.OpenTimes[index];

            DateTime bestMatch = DateTime.MinValue;
            double minDiff = double.MaxValue;

            foreach (var kv in _logData)
            {
                double diff = Math.Abs((kv.Key - barTime).TotalSeconds);

                if (diff < minDiff && kv.Key <= barTime.AddMinutes(5))
                {
                    minDiff = diff;
                    bestMatch = kv.Key;
                }
            }

            if (bestMatch != DateTime.MinValue)
            {
                var d = _logData[bestMatch];

                VwapSeries[index] = d[0];
                Top1Series[index] = d[1];
                Bot1Series[index] = d[2];
                Top2Series[index] = d[3];
                Bot2Series[index] = d[4];
            }
        }

        private void LoadLogFile()
        {
            if (!System.IO.File.Exists(_filePath))
                return;

            try
            {
                _logData.Clear();

                using (var fs = new FileStream(_filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var sr = new StreamReader(fs))
                {
                    sr.ReadLine(); // header

                    string line;
                    while ((line = sr.ReadLine()) != null)
                    {
                        string[] parts = line.Split(',');

                        if (parts.Length >= 6)
                        {
                            if (DateTime.TryParseExact(
                                parts[0],
                                "yyyy-MM-dd HH:mm:ss",
                                CultureInfo.InvariantCulture,
                                DateTimeStyles.None,
                                out DateTime time))
                            {
                                double vwap = double.Parse(parts[1], CultureInfo.InvariantCulture);
                                double top1 = double.Parse(parts[2], CultureInfo.InvariantCulture);
                                double bot1 = double.Parse(parts[3], CultureInfo.InvariantCulture);
                                double top2 = double.Parse(parts[4], CultureInfo.InvariantCulture);
                                double bot2 = double.Parse(parts[5], CultureInfo.InvariantCulture);

                                DateTime floored = new DateTime(
                                    time.Year, time.Month, time.Day,
                                    time.Hour, time.Minute, 0);

                                _logData[floored] = new double[] { vwap, top1, bot1, top2, bot2 };
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Print("LOAD ERROR: " + ex.Message);
            }
        }
    }
}