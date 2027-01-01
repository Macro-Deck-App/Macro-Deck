namespace MacroDeckHost.Infrastructure.Backups.Store;

public sealed class BackupWorkProgress
{
	public const double WriteCost = 3;

	public const double ValidateCost = 1;

	public const double FileCost = 2 * 1024 * 1024;

	public const double ScanFileCost = 64 * 1024;

	private readonly long _totalBytes;
	private readonly int _totalFiles;
	private readonly double _scanShare;

	private long _scanned;
	private long _scannedFiles;
	private long _newBytes;
	private long _newFiles;
	private long _written;
	private long _validated;
	private long _storedFiles;
	private bool _scanComplete;
	private double _fraction;

	// What is new is known only after the scan, so the expectation decides how much of the bar the scan gets.
	public BackupWorkProgress(long totalBytes, int totalFiles, long expectedNewBytes, int expectedNewFiles)
	{
		_totalBytes = Math.Max(0, totalBytes);
		_totalFiles = Math.Max(0, totalFiles);

		var scan = ScanWork(_totalBytes, _totalFiles);
		var save = SaveWork(expectedNewBytes, expectedNewFiles);
		_scanShare = scan + save > 0 ? scan / (scan + save) : 0;
	}

	public long TotalBytes => _totalBytes;

	public long Scanned => _scanned;

	public long NewBytes => _newBytes;

	public long Written => _written;

	public long Validated => _validated;

	public double Fraction => _fraction;

	public bool ScanComplete => _scanComplete;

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

	public double CompleteScan(long newBytes, int newFiles)
	{
		_scanComplete = true;
		_newBytes = newBytes;
		_newFiles = newFiles;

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
		var fraction = _scanComplete
			? _scanShare + (1 - _scanShare) * Saved()
			: _scanShare * Share(ScanWork(_scanned, _scannedFiles), ScanWork(_totalBytes, _totalFiles));

		// A file that grows while it is read counts for more than planned. What was shown never goes back.
		_fraction = Math.Max(_fraction, fraction);

		return _fraction;
	}

	private double Saved()
	{
		var total = SaveWork(_newBytes, _newFiles);
		var done = WriteCost * Math.Min(_written, _newBytes)
			+ ValidateCost * Math.Min(_validated, _newBytes)
			+ FileCost * Math.Min(_storedFiles, _newFiles);

		return total > 0 ? Share(done, total) : 1;
	}

	private static double ScanWork(long bytes, long files)
	{
		return bytes + ScanFileCost * files;
	}

	private static double SaveWork(long bytes, long files)
	{
		return (WriteCost + ValidateCost) * bytes + FileCost * files;
	}

	private static double Share(double done, double total)
	{
		return total > 0 ? Math.Clamp(done / total, 0, 1) : 0;
	}
}
