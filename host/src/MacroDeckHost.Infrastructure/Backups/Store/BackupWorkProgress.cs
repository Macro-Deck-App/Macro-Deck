namespace MacroDeckHost.Infrastructure.Backups.Store;

public sealed class BackupWorkProgress
{
	public const double WriteCost = 3;

	public const double ValidateCost = 1;

	public const double FileCost = 2 * 1024 * 1024;

	public const double ScanFileCost = 64 * 1024;

	private readonly long _totalBytes;
	private readonly int _totalFiles;

	private long _scanned;
	private long _scannedFiles;
	private long _newBytes;
	private long _written;
	private long _validated;
	private long _newFiles;
	private long _storedFiles;
	private bool _scanComplete;
	private double _fraction;

	public BackupWorkProgress(long totalBytes, int totalFiles = 0)
	{
		_totalBytes = Math.Max(0, totalBytes);
		_totalFiles = Math.Max(0, totalFiles);
	}

	public long TotalBytes => _totalBytes;

	public long Scanned => _scanned;

	public long NewBytes => _newBytes;

	public long Written => _written;

	public double Fraction => _fraction;

	public long Validated => _validated;

	public double Scan(long bytes)
	{
		_scanned += bytes;

		return Update();
	}

	public double ScanFile()
	{
		_scannedFiles++;

		return Update();
	}

	public void AddNew(long bytes)
	{
		_newBytes += bytes;
		_newFiles++;
	}

	public double CompleteScan()
	{
		_scanComplete = true;

		return Update();
	}

	public double Write(long bytes)
	{
		_written += bytes;

		return Update();
	}

	public double CompleteFile()
	{
		_storedFiles++;

		return Update();
	}

	public double Validate(long bytes)
	{
		_validated += bytes;

		return Update();
	}

	private double Update()
	{
		var scanTotal = Math.Max(_totalBytes, _scanned);
		var scanFiles = _scanComplete ? _scannedFiles : Math.Max(_totalFiles, _scannedFiles);
		var expectedNew = ExpectedNewBytes(scanTotal);
		var expectedFiles = ExpectedNewFiles(scanTotal, scanFiles);
		var total = scanTotal
			+ ScanFileCost * scanFiles
			+ (WriteCost + ValidateCost) * expectedNew
			+ FileCost * expectedFiles;
		var done = _scanned
			+ ScanFileCost * _scannedFiles
			+ WriteCost * Math.Min(_written, expectedNew)
			+ ValidateCost * Math.Min(_validated, expectedNew)
			+ FileCost * Math.Min(_storedFiles, expectedFiles);

		// The estimate of the new bytes moves while the scan runs. What was shown never goes back.
		var fraction = total > 0 ? Math.Clamp(done / total, 0, 1) : 0;
		_fraction = Math.Max(_fraction, fraction);

		return _fraction;
	}

	private double ExpectedNewBytes(long scanTotal)
	{
		if (_scanComplete)
		{
			return Math.Max(_newBytes, Math.Max(_written, _validated));
		}

		if (_scanned == 0)
		{
			return scanTotal;
		}

		return _newBytes + (double)(scanTotal - _scanned) * _newBytes / _scanned;
	}

	// Counted by files where the caller reports them: a large unchanged file read first says nothing
	// about how many of the small files after it are new.
	private double ExpectedNewFiles(long scanTotal, long scanFiles)
	{
		if (_scanComplete)
		{
			return Math.Max(_newFiles, _storedFiles);
		}

		if (_scannedFiles > 0)
		{
			return (double)_newFiles * scanFiles / _scannedFiles;
		}

		return _scanned == 0 ? 0 : (double)_newFiles * scanTotal / _scanned;
	}
}
