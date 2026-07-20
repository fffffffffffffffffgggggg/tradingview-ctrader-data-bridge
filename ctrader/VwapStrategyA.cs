using System;
using System.IO;
using System.Globalization;
using System.Collections.Generic;
using cAlgo.API;
using cAlgo.API.Internals;

namespace cAlgo.Robots
{
    [Robot(TimeZone = TimeZones.UTC, AccessRights = AccessRights.FullAccess)]
    public class VWAPStrategyAusingFile : Robot
    {

        public class TradeData
        {
            public long id;
            public double vwapWidthAtEntry;
        }

        [Parameter("Timeout (Sec)", DefaultValue = 3.0)]
        public double TimeoutSeconds { get; set; }

        [Parameter("Initial State", DefaultValue = BotState.WaitingForReset)]
        public BotState InitialState { get; set; }

        [Parameter("Euro fixed Risk",DefaultValue = 100)]
        public double EuroRisk{ get; set; }

        [Parameter("Trade Start Time", DefaultValue = "08:30")]
        public string StartTimeStr { get; set; }

        [Parameter("Trade End Time", DefaultValue = "16:30")]
        public string EndTimeStr { get; set; }

        private string Label = "StategyAVwapBot";

        

        public enum BotState { WaitingForReset, WaitingForEntry, InTrade }

        private double _vwap, _top1, _bot1, _top2, _bot2;
        private BotState _currentState;

        private TimeSpan _startTime;
        private TimeSpan _endTime;

        private string _vwapDataFilepath;
        private DateTime _lastDataTime = DateTime.MinValue;
        private bool _connectionLost = false;

        //trade loging params
        private string _tradeLogFilepath;

        private TradeData _curentTradeData = new();
        
        

        

        protected override void OnStart()
        {
            _currentState = InitialState;

            _startTime = TimeSpan.Parse(StartTimeStr);
            _endTime = TimeSpan.Parse(EndTimeStr);

            SetupFilePath();

            Timer.Start(TimeSpan.FromMilliseconds(250));

            Positions.Closed += OnPositionClosed;

            Print("CSV VWAP BOT ONLINE");
        }

        // ---------------- FILE PATH ----------------
        private void SetupFilePath()
        {
            
            string folder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                "cTrader_VWAP_Logs"
            );

            if (!Directory.Exists(folder))
                Directory.CreateDirectory(folder);



            _vwapDataFilepath = Path.Combine(folder, $"{SymbolName.ToUpper()}_VWAP_Data.csv");
            _tradeLogFilepath = Path.Combine(folder,$"{SymbolName.ToUpper()}_Trade_Log.csv");
            if (!System.IO.File.Exists(_tradeLogFilepath))
            {
                System.IO.File.WriteAllText(
                    _tradeLogFilepath,
                    "EntryTime,ExitTime,TradeType,EntryPrice,StopLoss,Volume,GrossProfit,NetProfit,vwapWidthAtEntry" + Environment.NewLine);
            }

        }

        // ---------------- CSV LOADER ----------------
        private void LoadLatestData()
        {
            if (!System.IO.File.Exists(_vwapDataFilepath))
                return;

            try
            {
                string lastLine = null;

                using (var fs = new FileStream(_vwapDataFilepath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var sr = new StreamReader(fs))
                {
                    string header = sr.ReadLine();
                    string line;

                    while ((line = sr.ReadLine()) != null)
                        lastLine = line;
                }

                if (string.IsNullOrEmpty(lastLine))
                    return;

                var parts = lastLine.Split(',');

                if (parts.Length < 6)
                    return;

                _vwap = double.Parse(parts[1], CultureInfo.InvariantCulture);
                _top1 = double.Parse(parts[2], CultureInfo.InvariantCulture);
                _bot1 = double.Parse(parts[3], CultureInfo.InvariantCulture);
                _top2 = double.Parse(parts[4], CultureInfo.InvariantCulture);
                _bot2 = double.Parse(parts[5], CultureInfo.InvariantCulture);

                _lastDataTime = Server.Time;
            }
            catch (Exception ex)
            {
                Print("CSV READ ERROR: " + ex.Message);
            }
        }

        // ---------------- MAIN LOOP ----------------
        protected override void OnTimer()
        {
            LoadLatestData();

            double secondsSince = (Server.Time - _lastDataTime).TotalSeconds;

            if (!_connectionLost && secondsSince > TimeoutSeconds)
            {
                _connectionLost = true;
                Print("DATA LOST");
            }
            else if (_connectionLost && secondsSince <= TimeoutSeconds)
            {
                _connectionLost = false;
                Print("DATA RESTORED");
            }

            // draw levels
            if (_vwap > 0)
            {
                Chart.DrawHorizontalLine("VWAP", _vwap, Color.Blue);
                Chart.DrawHorizontalLine("TOP1", _top1, Color.Green);
                Chart.DrawHorizontalLine("BOT1", _bot1, Color.Green);
                Chart.DrawHorizontalLine("TOP2", _top2, Color.Red);
                Chart.DrawHorizontalLine("BOT2", _bot2, Color.Red);
            }

            ProcessTradingLogic();

            Chart.DrawStaticText(
                "STATUS",
                $"State: {_currentState}\nVWAP: {_vwap}\nTop1: {_top1}\nBot1: {_bot1}",
                VerticalAlignment.Top,
                HorizontalAlignment.Left,
                Color.White
            );
        }

        // ---------------- TRADING (UNCHANGED LOGIC) ----------------
        private void ProcessTradingLogic()
        {
            //dont trade if theres no data
            if (_vwap == 0 || double.IsNaN(_vwap))
            {
                Print("no vwap data skiping trading logic");return;
            }
               

            //fetch open position.
            var position = Positions.Find(Label, SymbolName);

            //handle the posittion being manualy closed and synchronise state
            if(position == null && _currentState == BotState.InTrade)
            {
                _currentState = BotState.WaitingForReset;
               
               Print("Position cancelled. Returning to state waiting for reset.");
            }
            //handle just opened positions
            if (position != null &&_currentState != BotState.InTrade)
            {
                _currentState = BotState.InTrade;
                Print("position found under "+ SymbolName);
                
            }
            //handle in trade botstate
            if(_currentState == BotState.InTrade)
            {
                ManageOpenTrades(position,_vwap);
                return;
            }

            var currentTime = Server.Time.TimeOfDay;


            if (_currentState == BotState.WaitingForReset)
            {
                if (CheckTouch(Symbol.Bid, Symbol.Ask, _vwap))
                {
                    Print("vwap touch. switching state to waiting for entry");
                    _currentState = BotState.WaitingForEntry;
                }
                    
            }
            else if (_currentState == BotState.WaitingForEntry)
            {
                if (CheckTouch(Symbol.Bid, Symbol.Ask, _top1))
                {
                    //handle a touch causing entry.
                    
                    //if we are outside of trading window, dont place order just switch state to waiting for reset.
                    if (currentTime < _startTime || currentTime > _endTime)
                    {
                        _currentState = BotState.WaitingForReset;
                        Print(" top hit outside of hours, switching state to waiting for reset");
                        return;
                    }
                    //otherwise execute an order 
                    Print("top hit Inside trading hours. Entering trade");
                   ExecuteOrder(TradeType.Sell, _top1, _top2);
                }
                

                else if (CheckTouch(Symbol.Bid, Symbol.Ask, _bot1))
                {
                    //handle a touch causing entry.
                    
                    //if we are outside of trading window, dont place order just switch state to waiting for reset.
                    if (currentTime < _startTime || currentTime > _endTime)
                    {
                        _currentState = BotState.WaitingForReset;
                        Print(" bot hit outside of hours, switching state to waiting for reset");

                        return;
                    }
                    //otherwise execute an order 
                    Print("bot hit Inside trading hours. Entering trade");
                    ExecuteOrder(TradeType.Buy, _bot1, _bot2);
                }

            }
        }

        private bool CheckTouch(double bid, double ask, double level)
        {
            return (bid >= level && ask <= level) ||
                   Math.Abs(bid - level) <= Symbol.PipSize;
        }

        private void ExecuteOrder(TradeType type, double entry, double sl)
        {
            double slPips = Math.Abs(entry - sl) / Symbol.PipSize;
            double volume = Symbol.VolumeForFixedRisk(EuroRisk, slPips, RoundingMode.Down);

            TradeResult result =  ExecuteMarketOrder(type, SymbolName, volume, Label);
            if(result.IsSuccessful)
            {
                TradeResult slResult =  result.Position.ModifyStopLossPrice(sl);
                if(!slResult.IsSuccessful)
                {
                    Print("could not place stop loss! canceling order.");
                    result.Position.Close();
                }else{
                    Print("new pos opened sucesfully");
                    //save entry
                    
                    _curentTradeData = new();
                    _curentTradeData.id = result.Position.Id;
                    _curentTradeData.vwapWidthAtEntry = Math.Abs(_vwap-_top1);
                    }

            }
        }

        private void ManageOpenTrades(Position pos, double vwapPrice)
        {

            //check for a vwap touch and close the position
            if(CheckTouch(Symbol.Bid,Symbol.Ask,vwapPrice))
            {
                Print("vwap touched closing open position");
                ClosePosition(pos);
            }


        }

        private void OnPositionClosed(PositionClosedEventArgs args)
        {
            var p = args.Position;
            if (p.Id!=_curentTradeData.id){
                Print("position closed. but id mismatch unable to log trade");
                return;
            }
            string line = string.Join(",",
                p.EntryTime.ToString("yyyy-MM-dd HH:mm:ss"),
                Server.Time.ToString("yyyy-MM-dd HH:mm:ss"),
                p.TradeType,
                p.EntryPrice,
                p.StopLoss,
                //exat close price
                p.VolumeInUnits,
                p.GrossProfit,
                p.NetProfit,
                _curentTradeData.vwapWidthAtEntry
            );

            System.IO.File.AppendAllText(_tradeLogFilepath, line + Environment.NewLine);
        }
        protected override void OnStop()
        {
            Print("STOPPED");
        }
    }
}