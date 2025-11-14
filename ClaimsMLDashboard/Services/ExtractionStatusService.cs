using System.Diagnostics;

namespace ClaimsMLDashboard.Services;

public class ExtractionStatusService
{
    private readonly string _extractorPath;
    private readonly string _outputPath;
    private Process? _currentProcess;
    private readonly List<string> _logMessages = new();
    private DateTime _startTime;
    
    public event EventHandler<ExtractionProgressEventArgs>? ProgressUpdated;
    
    public bool IsRunning => _currentProcess != null && !_currentProcess.HasExited;
    public DateTime? StartTime => _startTime != DateTime.MinValue ? _startTime : null;
    public TimeSpan? ElapsedTime => StartTime.HasValue ? DateTime.Now - StartTime.Value : null;
    public int ClaimsProcessed { get; private set; }
    public int LineItemsProcessed { get; private set; }
    public string CurrentStep { get; private set; } = "Idle";
    public List<string> LogMessages => _logMessages.ToList();
    
    public ExtractionStatusService()
    {
        var basePath = Directory.GetCurrentDirectory();
        _extractorPath = Path.Combine(basePath, "..", "ClaimsFeatureExtractor");
        _outputPath = Path.Combine(_extractorPath, "output");
    }
    
    public async Task StartExtractionAsync()
    {
        if (IsRunning)
        {
            throw new InvalidOperationException("Extraction is already running");
        }
        
        _startTime = DateTime.Now;
        _logMessages.Clear();
        ClaimsProcessed = 0;
        LineItemsProcessed = 0;
        CurrentStep = "Starting...";
        
        var processInfo = new ProcessStartInfo
        {
            FileName = "dotnet",
            Arguments = "run",
            WorkingDirectory = _extractorPath,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        
        _currentProcess = new Process { StartInfo = processInfo };
        
        _currentProcess.OutputDataReceived += OnOutputReceived;
        _currentProcess.ErrorDataReceived += OnErrorReceived;
        
        _currentProcess.Start();
        _currentProcess.BeginOutputReadLine();
        _currentProcess.BeginErrorReadLine();
        
        AddLog("Extraction started");
        NotifyProgress();
        
        // Monitor in background
        _ = Task.Run(async () =>
        {
            await _currentProcess.WaitForExitAsync();
            CurrentStep = "Completed";
            AddLog($"Extraction finished with exit code: {_currentProcess.ExitCode}");
            NotifyProgress();
        });
    }
    
    public void StopExtraction()
    {
        if (_currentProcess != null && !_currentProcess.HasExited)
        {
            _currentProcess.Kill();
            CurrentStep = "Stopped";
            AddLog("Extraction stopped by user");
            NotifyProgress();
        }
    }
    
    public ExtractionStatus GetStatus()
    {
        // Check for output files
        var files = Directory.Exists(_outputPath) 
            ? Directory.GetFiles(_outputPath, "*.csv") 
            : Array.Empty<string>();
        
        var claimsFile = files.FirstOrDefault(f => f.Contains("fully_paid_claims"));
        var lineItemsFile = files.FirstOrDefault(f => f.Contains("line_item_features"));
        
        if (claimsFile != null && File.Exists(claimsFile))
        {
            ClaimsProcessed = File.ReadLines(claimsFile).Count() - 1; // -1 for header
        }
        
        if (lineItemsFile != null && File.Exists(lineItemsFile))
        {
            LineItemsProcessed = File.ReadLines(lineItemsFile).Count() - 1;
        }
        
        return new ExtractionStatus
        {
            IsRunning = IsRunning,
            StartTime = StartTime,
            ElapsedTime = ElapsedTime,
            ClaimsProcessed = ClaimsProcessed,
            LineItemsProcessed = LineItemsProcessed,
            CurrentStep = CurrentStep,
            RecentLogs = _logMessages.TakeLast(20).ToList()
        };
    }
    
    private void OnOutputReceived(object sender, DataReceivedEventArgs e)
    {
        if (!string.IsNullOrWhiteSpace(e.Data))
        {
            AddLog(e.Data);
            ParseProgress(e.Data);
            NotifyProgress();
        }
    }
    
    private void OnErrorReceived(object sender, DataReceivedEventArgs e)
    {
        if (!string.IsNullOrWhiteSpace(e.Data))
        {
            AddLog($"ERROR: {e.Data}");
            NotifyProgress();
        }
    }
    
    private void ParseProgress(string message)
    {
        // Parse different stages
        if (message.Contains("STEP 1"))
        {
            CurrentStep = "Extracting Fully Paid Claims";
        }
        else if (message.Contains("STEP 2"))
        {
            CurrentStep = "Extracting Line Item Features";
        }
        else if (message.Contains("STEP 3"))
        {
            CurrentStep = "Calculating Statistics";
        }
        else if (message.Contains("Found") && message.Contains("claims"))
        {
            var parts = message.Split(' ');
            foreach (var part in parts)
            {
                if (int.TryParse(part.Replace(",", ""), out int count))
                {
                    ClaimsProcessed = count;
                    break;
                }
            }
        }
        else if (message.Contains("Extracted") && message.Contains("line items"))
        {
            var parts = message.Split(' ');
            foreach (var part in parts)
            {
                if (int.TryParse(part.Replace(",", ""), out int count))
                {
                    LineItemsProcessed = count;
                    break;
                }
            }
        }
    }
    
    private void AddLog(string message)
    {
        var timestamp = DateTime.Now.ToString("HH:mm:ss");
        _logMessages.Add($"[{timestamp}] {message}");
        
        // Keep last 100 messages
        if (_logMessages.Count > 100)
        {
            _logMessages.RemoveAt(0);
        }
    }
    
    private void NotifyProgress()
    {
        ProgressUpdated?.Invoke(this, new ExtractionProgressEventArgs
        {
            ClaimsProcessed = ClaimsProcessed,
            LineItemsProcessed = LineItemsProcessed,
            CurrentStep = CurrentStep,
            IsRunning = IsRunning
        });
    }
}

public class ExtractionStatus
{
    public bool IsRunning { get; set; }
    public DateTime? StartTime { get; set; }
    public TimeSpan? ElapsedTime { get; set; }
    public int ClaimsProcessed { get; set; }
    public int LineItemsProcessed { get; set; }
    public string CurrentStep { get; set; } = "Idle";
    public List<string> RecentLogs { get; set; } = new();
}

public class ExtractionProgressEventArgs : EventArgs
{
    public int ClaimsProcessed { get; set; }
    public int LineItemsProcessed { get; set; }
    public string CurrentStep { get; set; } = "";
    public bool IsRunning { get; set; }
}
