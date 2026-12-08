using System.Security.Cryptography;
using MacroDeckHost.Infrastructure.Backups.Crypto;

namespace MacroDeckHost.Infrastructure.Backups.Store;

public sealed class VerifyingReadStream : Stream
{
	private readonly Stream _inner;
	private readonly IncrementalHash _hash;
	private readonly string _expectedDigest;
	private readonly long _maximumLength;

	private long _read;
	private bool _verified;

	public VerifyingReadStream(Stream inner, IncrementalHash hash, string expectedDigest, long maximumLength)
	{
		_inner = inner;
		_hash = hash;
		_expectedDigest = expectedDigest;
		_maximumLength = maximumLength;
	}

	public override bool CanRead => true;

	public override bool CanSeek => false;

	public override bool CanWrite => false;

	public override long Length => throw new NotSupportedException();

	public override long Position
	{
		get => _read;
		set => throw new NotSupportedException();
	}

	public override int Read(byte[] buffer, int offset, int count)
	{
		return Read(buffer.AsSpan(offset, count));
	}

	public override int Read(Span<byte> buffer)
	{
		if (buffer.IsEmpty)
		{
			return 0;
		}

		var read = _inner.Read(buffer);
		Account(buffer[..read]);

		return read;
	}

	public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
	{
		if (buffer.IsEmpty)
		{
			return 0;
		}

		var read = await _inner.ReadAsync(buffer, cancellationToken);
		Account(buffer.Span[..read]);

		return read;
	}

	public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
	{
		return ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();
	}

	public override void Flush()
	{
	}

	public override long Seek(long offset, SeekOrigin origin)
	{
		throw new NotSupportedException();
	}

	public override void SetLength(long value)
	{
		throw new NotSupportedException();
	}

	public override void Write(byte[] buffer, int offset, int count)
	{
		throw new NotSupportedException();
	}

	protected override void Dispose(bool disposing)
	{
		if (disposing)
		{
			_hash.Dispose();
			_inner.Dispose();
		}

		base.Dispose(disposing);
	}

	private void Account(ReadOnlySpan<byte> chunk)
	{
		if (chunk.IsEmpty)
		{
			Verify();
			return;
		}

		_read += chunk.Length;
		if (_read > _maximumLength)
		{
			throw new BackupCryptoException(BackupDecryptResult.TooLarge,
				"The content expands beyond its recorded size.");
		}

		_hash.AppendData(chunk);
	}

	private void Verify()
	{
		if (_verified)
		{
			return;
		}

		_verified = true;
		var digest = Convert.ToHexStringLower(_hash.GetHashAndReset());
		if (!string.Equals(digest, _expectedDigest, StringComparison.OrdinalIgnoreCase))
		{
			throw new BackupCryptoException(BackupDecryptResult.Corrupt,
				"The content does not match its recorded checksum.");
		}
	}
}
