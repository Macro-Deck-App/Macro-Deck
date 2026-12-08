namespace MacroDeckHost.Infrastructure.Backups.Store;

public sealed class BackupWorkProgress
{
	public const double WriteCost = 3;

	public const double ValidateCost = 1;

	public const double FileCost = 2 * 1024 * 1024;

	private readonly long _totalBytes;

	private long _scanned;
	private long _newBytes;
	private long _written;
	private long _validated;
	private long _newFiles;
	private long _storedFiles;
	private bool _scanComplete;
	private double _fraction;

	public BackupWorkProgress(long totalBytes)
	{
		_totalBytes = Math.Max(0, totalBytes);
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
		var expectedNew = ExpectedNewBytes(scanTotal);
		var expectedFiles = ExpectedNewFiles(scanTotal);
		var total = scanTotal + (WriteCost + ValidateCost) * expectedNew + FileCost * expectedFiles;
		var done = _scanned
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

	private double ExpectedNewFiles(long scanTotal)
	{
		if (_scanComplete)
		{
			return Math.Max(_newFiles, _storedFiles);
		}

		return _scanned == 0 ? 0 : (double)_newFiles * scanTotal / _scanned;
	}
}
