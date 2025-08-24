using System;
using System.IO;
using System.Linq;
using System.Text;
using cAlgo.API;
using cAlgo.API.Collections;
using cAlgo.API.Indicators;
using cAlgo.API.Internals;

namespace cAlgo.Robots
{
    [Robot(AccessRights = AccessRights.FullAccess, AddIndicators = true)]
    public class HaruQuantCbotsingle : Robot
    {

        #region GLOBAL VARIABLES
        //-GLOBAL VARIABLES-//
        //The variables included in this section are global, hence they can be used in any part of the code
        //It is useful to add a comment to remember what is the variable for

        bool IsPreChecksOk=false;                 //Indicates if the pre checks are satisfied
        Symbol symbol;
        private Logger logger;                     //Logger instance for file-based logging


        #endregion
      
        protected override void OnStart()
        {
           // 1. OnStart - Start the cBot
           logger = new Logger("HaruQuant-Cbot", TimeZoneInfo.Utc);     // Initialize Logger
           logger.Info("HaruQuant-Cbot-single started");

           // 2. Pre Checks
           // It is useful to set a function to check the integrity of the initial parameters and call it as first thing
           symbol = Symbols.GetSymbol(SymbolName);
           CheckPreChecks();

           // If the initial pre checks have something wrong, stop the program
           if (!IsPreChecksOk)
           {
            logger.Error("Pre checks failed, stopping the program");
            Print("Pre checks failed, stopping the program");
            Stop();
            return;
           }

           // 3. Initialize global variables
            InitializeVariables();
           
           logger.Info("cBot initialization completed successfully");

        }

        protected override void OnTick()
        {
            
        }

        protected override void OnBar()
        {
            
        }

        protected override void OnStop()
        {
            // Handle cBot stop here
            logger.Info("cBot stopping...");
            logger.Dispose(); // Ensure all logs are flushed and file is closed
        }

        #region CUSTOM FUNCTIONS
        private void CheckPreChecks()
        {
            logger.Info("Pre-checks validation");

            //Check if Trading is allowed
            if (!symbol.IsTradingEnabled)
            {
                logger.Error($"Error: {symbol.Name} is not available for trading.");
                return;
            }

            IsPreChecksOk=true;
            logger.Info("All pre-checks passed successfully");
        }

        private void InitializeVariables()
        {
            // Initialize global variables here
        }
        
        #endregion
    }

    #region LOGGER CLASS
    /// <summary>
    /// Comprehensive logging class for cBot with file-based logging capabilities
    /// Supports multiple log levels, automatic file rotation, and thread-safe operations
    /// </summary>
    public class Logger : IDisposable
    {
        public enum LogLevel
        {
            Debug = 0,
            Info = 1,
            Warning = 2,
            Error = 3
        }

        private readonly string _logDirectory;
        private readonly string _logFilePrefix;
        private readonly TimeZoneInfo _timeZone;
        private StreamWriter _logWriter;
        private readonly object _lockObject = new object();
        private string _currentLogFile;
        private DateTime _currentLogDate;
        private LogLevel _minimumLogLevel = LogLevel.Debug;
        private bool _disposed = false;

        // Configuration constants
        private const int MAX_LOG_FILE_SIZE_MB = 10;
        private const int MAX_LOG_FILES_TO_KEEP = 30;

        public Logger(string logFilePrefix, TimeZoneInfo timeZone, LogLevel minimumLogLevel = LogLevel.Debug)
        {
            _logFilePrefix = logFilePrefix;
            _timeZone = timeZone;
            _minimumLogLevel = minimumLogLevel;
            
            // Create logs directory in cBot's data folder
            _logDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), 
                                       "cTrader", "Logs", "cBots", logFilePrefix);
            
            Directory.CreateDirectory(_logDirectory);
            InitializeLogFile();
            CleanupOldLogFiles();
            
            // Log the logger initialization
            WriteLog(LogLevel.Info, "Logger initialized successfully", "SYSTEM");
        }

        public LogLevel MinimumLogLevel
        {
            get => _minimumLogLevel;
            set => _minimumLogLevel = value;
        }

        public void Debug(string message, string context = "")
        {
            WriteLog(LogLevel.Debug, message, context);
        }

        public void Info(string message, string context = "")
        {
            WriteLog(LogLevel.Info, message, context);
        }

        public void Warning(string message, string context = "")
        {
            WriteLog(LogLevel.Warning, message, context);
        }

        public void Error(string message, string context = "")
        {
            WriteLog(LogLevel.Error, message, context);
        }

        public void Error(Exception exception, string additionalMessage = "", string context = "")
        {
            var message = string.IsNullOrEmpty(additionalMessage) 
                ? $"Exception: {exception.Message}" 
                : $"{additionalMessage} - Exception: {exception.Message}";
            
            WriteLog(LogLevel.Error, $"{message}\nStackTrace: {exception.StackTrace}", context);
        }

        private void WriteLog(LogLevel level, string message, string context)
        {
            if (level < _minimumLogLevel || _disposed)
                return;

            lock (_lockObject)
            {
                try
                {
                    var now = TimeZoneInfo.ConvertTime(DateTime.UtcNow, _timeZone);
                    
                    // Check if we need to rotate the log file (new day or file too large)
                    if (ShouldRotateLogFile(now))
                    {
                        RotateLogFile();
                    }

                    var logEntry = FormatLogEntry(now, level, message, context);
                    _logWriter?.WriteLine(logEntry);
                    _logWriter?.Flush(); // Ensure immediate write to disk
                }
                catch (Exception ex)
                {
                    // Fallback to console if file logging fails
                    Console.WriteLine($"Logger Error: {ex.Message}");
                }
            }
        }

        private string FormatLogEntry(DateTime timestamp, LogLevel level, string message, string context)
        {
            var contextPart = string.IsNullOrEmpty(context) ? "" : $" [{context}]";
            return $"{timestamp:yyyy-MM-dd HH:mm:ss.fff} [{level.ToString().ToUpper()}]{contextPart} {message}";
        }

        private void InitializeLogFile()
        {
            var now = TimeZoneInfo.ConvertTime(DateTime.UtcNow, _timeZone);
            _currentLogDate = now.Date;
            _currentLogFile = Path.Combine(_logDirectory, $"{_logFilePrefix}_{now:yyyyMMdd}.log");
            
            // Open file in append mode to continue existing log or create new one
            _logWriter = new StreamWriter(_currentLogFile, append: true, Encoding.UTF8)
            {
                AutoFlush = false // We'll flush manually for better performance
            };
        }

        private bool ShouldRotateLogFile()
        {
            var now = TimeZoneInfo.ConvertTime(DateTime.UtcNow, _timeZone);
            return ShouldRotateLogFile(now);
        }

        private bool ShouldRotateLogFile(DateTime now)
        {
            // Rotate if it's a new day
            if (now.Date != _currentLogDate)
                return true;

            // Rotate if file is too large
            if (File.Exists(_currentLogFile))
            {
                var fileInfo = new FileInfo(_currentLogFile);
                if (fileInfo.Length > MAX_LOG_FILE_SIZE_MB * 1024 * 1024)
                    return true;
            }

            return false;
        }

        private void RotateLogFile()
        {
            try
            {
                _logWriter?.Dispose();
                
                var now = TimeZoneInfo.ConvertTime(DateTime.UtcNow, _timeZone);
                
                // If the file is too large, add a sequence number
                if (now.Date == _currentLogDate && File.Exists(_currentLogFile))
                {
                    var sequenceNumber = 1;
                    string newFileName;
                    do
                    {
                        newFileName = Path.Combine(_logDirectory, 
                            $"{_logFilePrefix}_{now:yyyyMMdd}_{sequenceNumber:D2}.log");
                        sequenceNumber++;
                    }
                    while (File.Exists(newFileName));
                    
                    _currentLogFile = newFileName;
                }
                else
                {
                    _currentLogDate = now.Date;
                    _currentLogFile = Path.Combine(_logDirectory, $"{_logFilePrefix}_{now:yyyyMMdd}.log");
                }

                _logWriter = new StreamWriter(_currentLogFile, append: true, Encoding.UTF8)
                {
                    AutoFlush = false
                };
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Logger rotation error: {ex.Message}");
            }
        }

        private void CleanupOldLogFiles()
        {
            try
            {
                var logFiles = Directory.GetFiles(_logDirectory, $"{_logFilePrefix}_*.log")
                                      .Select(f => new FileInfo(f))
                                      .OrderByDescending(f => f.CreationTime)
                                      .Skip(MAX_LOG_FILES_TO_KEEP)
                                      .ToArray();

                foreach (var file in logFiles)
                {
                    try
                    {
                        file.Delete();
                    }
                    catch
                    {
                        // Ignore individual file deletion errors
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Logger cleanup error: {ex.Message}");
            }
        }

        public void Flush()
        {
            lock (_lockObject)
            {
                _logWriter?.Flush();
            }
        }

        public void Dispose()
        {
            if (_disposed)
                return;

            lock (_lockObject)
            {
                WriteLog(LogLevel.Info, "Logger shutting down", "SYSTEM");
                _logWriter?.Flush();
                _logWriter?.Dispose();
                _disposed = true;
            }
        }

        /// <summary>
        /// Gets the current log file path for external access
        /// </summary>
        public string CurrentLogFile => _currentLogFile;

        /// <summary>
        /// Gets the log directory path
        /// </summary>
        public string LogDirectory => _logDirectory;
    }
    #endregion
}