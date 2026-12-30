using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using MacroDeckHost.Application.Packaging;

namespace MacroDeckHost.Application.Themes;

public sealed record ThemePackageContent(ThemeDocument Document, IReadOnlyDictionary<string, byte[]> Files);

public sealed record ThemePackageReadResult(
	ThemePackageContent? Content,
	ThemeRejection? Rejection,
	IReadOnlyList<string> IgnoredPaths);

public static class ThemePackage
{
	public const string FileExtension = ".macroDeckTheme";
	public const int FormatVersion = 1;

	private const string ManifestName = "manifest.json";
	private const string DocumentName = "theme.json";
	private const string DigestPrefix = "sha256:";

	private static readonly string[] _previewNames = ["preview.png", "preview.jpg", "preview.jpeg"];

	private static readonly HashSet<string> _undeclaredNames = new(StringComparer.OrdinalIgnoreCase)
	{
		ManifestName,
		"certificate.json",
		"certificate.sig",
		"issuer.json",
		"issuer.sig"
	};

	private static readonly JsonSerializerOptions _json = new()
	{
		PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
		DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
		WriteIndented = true,
		Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
	};

	public static bool IsPackage(ReadOnlySpan<byte> content)
	{
		return content.StartsWith("PK"u8);
	}

	public static ThemePackageReadResult Read(byte[] content)
	{
		if (content.Length > ThemePackageLimits.MaxArchiveBytes)
		{
			return Rejected(ThemeRejection.PackageTooLarge);
		}

		try
		{
			using var stream = new MemoryStream(content, false);
			using var archive = new ZipArchive(stream, ZipArchiveMode.Read);
			return ReadEntries(archive, out var files) is { } rejection ? Rejected(rejection) : ReadFiles(files);
		}
		catch (Exception exception) when (exception is InvalidDataException
			or JsonException
			or NotSupportedException
			or EndOfStreamException
			or ArgumentException)
		{
			return Rejected(ThemeRejection.InvalidPackage);
		}
	}

	public static byte[] Write(ThemeDocument document, Func<string, byte[]> readAsset)
	{
		var files = new SortedDictionary<string, byte[]>(StringComparer.Ordinal);
		var packaged = ThemeAssets.Replace(document,
			use =>
			{
				files[use.PackageName] = readAsset(use.File);
				return use.PackageName;
			});
		files[DocumentName] = ThemeDocumentWriter.Write(packaged);

		var manifest = new Manifest
		{
			FormatVersion = FormatVersion,
			Id = document.Id,
			Name = document.Name,
			Author = NullIfEmpty(document.Author),
			Version = NullIfEmpty(document.Version),
			Description = NullIfEmpty(document.Description),
			Files = files.Select(file => new PackageFileDigest
				{
					Path = file.Key,
					Sha256 = Digest(file.Value),
					Size = file.Value.Length
				})
				.ToList()
		};

		using var buffer = new MemoryStream();
		using (var archive = new ZipArchive(buffer, ZipArchiveMode.Create, true))
		{
			WriteEntry(archive, ManifestName, JsonSerializer.SerializeToUtf8Bytes(manifest, _json));
			foreach (var (name, file) in files)
			{
				WriteEntry(archive, name, file);
			}
		}

		return buffer.ToArray();
	}

	private static ThemeRejection? ReadEntries(ZipArchive archive, out Dictionary<string, byte[]> files)
	{
		files = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
		if (archive.Entries.Count > ThemePackageLimits.MaxEntries)
		{
			return ThemeRejection.PackageTooLarge;
		}

		long total = 0;
		foreach (var entry in archive.Entries)
		{
			if (entry.FullName.EndsWith('/') && entry.Length == 0)
			{
				continue;
			}

			if (!ThemeImages.IsAssetPath(entry.FullName) || files.ContainsKey(entry.FullName))
			{
				return ThemeRejection.InvalidPackage;
			}

			var limit = Math.Min(MaxBytes(entry.FullName), ThemePackageLimits.MaxUnpackedBytes - total);
			if (ReadAtMost(entry, limit) is not { } file)
			{
				return ThemeRejection.PackageTooLarge;
			}

			total += file.Length;
			files.Add(entry.FullName, file);
		}

		return null;
	}

	private static long MaxBytes(string name)
	{
		return name switch
		{
			ManifestName => ThemePackageLimits.MaxManifestBytes,
			DocumentName => ThemeDocumentReader.MaxBytes,
			_ => ThemePackageLimits.MaxAssetBytes
		};
	}

	// The size in the archive header is only a claim, so the limit counts what is really unpacked.
	private static byte[]? ReadAtMost(ZipArchiveEntry entry, long limit)
	{
		using var source = entry.Open();
		using var target = new MemoryStream();
		var buffer = new byte[81920];
		int read;
		while ((read = source.Read(buffer)) > 0)
		{
			if (target.Length + read > limit)
			{
				return null;
			}

			target.Write(buffer, 0, read);
		}

		return target.ToArray();
	}

	private static ThemePackageReadResult ReadFiles(Dictionary<string, byte[]> files)
	{
		if (!files.TryGetValue(ManifestName, out var manifestBytes)
			|| JsonSerializer.Deserialize<Manifest>(manifestBytes, _json) is not { FormatVersion: >= 1 } manifest)
		{
			return Rejected(ThemeRejection.InvalidPackage);
		}

		if (manifest.FormatVersion > FormatVersion)
		{
			return Rejected(ThemeRejection.NewerPackageVersion);
		}

		if (!files.TryGetValue(DocumentName, out var documentBytes) || !MatchesDeclaration(files, manifest.Files))
		{
			return Rejected(ThemeRejection.InvalidPackage);
		}

		var read = ThemeDocumentReader.Read(documentBytes);
		if (read.Document is not { } document)
		{
			return Rejected(read.Rejection!.Value);
		}

		document = document with { Preview = document.Preview ?? _previewNames.FirstOrDefault(files.ContainsKey) };

		return document.Id == manifest.Id && document.Name == manifest.Name?.Trim()
			? new ThemePackageReadResult(new ThemePackageContent(document, files), null, read.IgnoredPaths)
			: Rejected(ThemeRejection.InvalidPackage);
	}

	private static bool MatchesDeclaration(Dictionary<string, byte[]> files, List<PackageFileDigest>? declared)
	{
		if (declared is null || declared.Any(file => file?.Path is null))
		{
			return false;
		}

		var expected = files.Keys.Where(name => !_undeclaredNames.Contains(name)).Order(StringComparer.Ordinal);
		return expected.SequenceEqual(declared.Select(file => file.Path).Order(StringComparer.Ordinal))
			&& declared.All(file => files[file.Path].Length == file.Size && Digest(files[file.Path]) == file.Sha256);
	}

	private static string Digest(byte[] content)
	{
		return DigestPrefix + Convert.ToHexStringLower(SHA256.HashData(content));
	}

	private static void WriteEntry(ZipArchive archive, string name, byte[] content)
	{
		using var target = archive.CreateEntry(name, CompressionLevel.Optimal).Open();
		target.Write(content);
	}

	private static string? NullIfEmpty(string text)
	{
		return text.Length == 0 ? null : text;
	}

	private static ThemePackageReadResult Rejected(ThemeRejection rejection)
	{
		return new ThemePackageReadResult(null, rejection, []);
	}

	private sealed class Manifest
	{
		public int FormatVersion { get; set; }

		public string? Id { get; set; }

		public string? Name { get; set; }

		public string? Author { get; set; }

		public string? Version { get; set; }

		public string? Description { get; set; }

		public List<PackageFileDigest>? Files { get; set; }

		public PackageSignature? Signature { get; set; }
	}
}
