// Copyright (c) Microsoft. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.KernelMemory.Diagnostics;
using Microsoft.KernelMemory.Pipeline;

namespace Microsoft.KernelMemory.FileSystem.DevTools;

#pragma warning disable CA1031 // need to catch all exceptions

/// <summary>
/// Simple file system abstraction that saves data to text files.
/// </summary>
internal sealed class DiskFileSystem : IFileSystem
{
    private const string DefaultVolumeName = "__default__";

    private readonly ILogger _log;
    private readonly IMimeTypeDetection _mimeTypeDetection;
    private readonly string _dataPath;

    public DiskFileSystem(
        string directory,
        IMimeTypeDetection? mimeTypeDetection = null,
        ILoggerFactory? loggerFactory = null)
    {
        this._dataPath = Path.GetFullPath(directory);
        this._mimeTypeDetection = mimeTypeDetection ?? new MimeTypesDetection();
        this._log = (loggerFactory ?? DefaultLogger.Factory).CreateLogger<DiskFileSystem>();
        this.CreateDirectory(this._dataPath);
    }

    #region Volume API

    /// <inheritdoc />
    public Task CreateVolumeAsync(string volume, CancellationToken cancellationToken = default)
    {
        volume = ValidateVolumeName(volume);
        var path = this.GetContainedPath(volume);
#pragma warning disable CA1849 // there is no async option in .NET 6
        this.CreateDirectory(path);
#pragma warning restore CA1849
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<bool> VolumeExistsAsync(string volume, CancellationToken cancellationToken = default)
    {
        volume = ValidateVolumeName(volume);
        var path = this.GetContainedPath(volume);
        return Task.FromResult(Directory.Exists(path));
    }

    /// <inheritdoc />
    public async Task DeleteVolumeAsync(string volume, CancellationToken cancellationToken = default)
    {
        volume = ValidateVolumeName(volume);
        var path = this.GetContainedPath(volume);
        this._log.LogWarning("Deleting storage volume {Volume}", volume);
        for (int attempt = 1; attempt <= 5; attempt++)
        {
            if (!Directory.Exists(path))
            {
                return;
            }

            try
            {
                Directory.Delete(path, true);
                return;
            }
            catch (IOException e) when (e.Message.Contains("not empty", StringComparison.OrdinalIgnoreCase))
            {
                await Task.Delay(TimeSpan.FromMilliseconds(attempt * 75), cancellationToken).ConfigureAwait(false);
            }
        }
    }

    /// <inheritdoc />
    public Task<IEnumerable<string>> ListVolumesAsync(CancellationToken cancellationToken = default)
    {
        var result = new List<string>();
        if (Directory.Exists(this._dataPath))
        {
            var list = Directory.GetDirectories(this._dataPath);
            result.AddRange(list.Select(Path.GetFileName)!);
        }

        return Task.FromResult((IEnumerable<string>)result);
    }

    #endregion

    #region Directory API

    /// <inheritdoc />
    public Task CreateDirectoryAsync(string volume, string relPath, CancellationToken cancellationToken = default)
    {
        volume = ValidateVolumeName(volume);
        relPath = ValidatePath(relPath);
        var path = this.GetContainedPath(volume, relPath);
        this.CreateDirectory(path);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task DeleteDirectoryAsync(string volume, string relPath, CancellationToken cancellationToken = default)
    {
        volume = ValidateVolumeName(volume);
        relPath = ValidatePath(relPath);
        var path = this.GetContainedPath(volume, relPath);
        if (Directory.Exists(path))
        {
            Directory.Delete(path, true);
        }

        return Task.CompletedTask;
    }

    #endregion

    #region File API

    /// <inheritdoc />
    public async Task WriteFileAsync(string volume, string relPath, string fileName, Stream streamContent, CancellationToken cancellationToken = default)
    {
        volume = ValidateVolumeName(volume);
        var path = this.GetContainedPath(volume);
#pragma warning disable CA1849 // there is no async option in .NET 6
        this.CreateDirectory(path);
#pragma warning restore CA1849
        relPath = ValidatePath(relPath);
        fileName = ValidateFileName(fileName);
        path = this.GetContainedPath(volume, relPath, fileName);
        this._log.LogTrace("Writing storage file {FileName}", fileName);
        BinaryData data = await BinaryData.FromStreamAsync(streamContent, cancellationToken).ConfigureAwait(false);
        await File.WriteAllBytesAsync(path, data.ToArray(), cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task WriteFileAsync(string volume, string relPath, string fileName, string data, CancellationToken cancellationToken = default)
    {
        volume = ValidateVolumeName(volume);
        var path = this.GetContainedPath(volume);
#pragma warning disable CA1849 // there is no async option in .NET 6
        this.CreateDirectory(path);
#pragma warning restore CA1849
        relPath = ValidatePath(relPath);
        fileName = ValidateFileName(fileName);
        path = this.GetContainedPath(volume, relPath, fileName);
        this._log.LogTrace("Writing storage file {FileName}", fileName);
        await File.WriteAllBytesAsync(path, new BinaryData(data).ToArray(), cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<BinaryData> ReadFileAsBinaryAsync(string volume, string relPath, string fileName, CancellationToken cancellationToken = default)
    {
        volume = ValidateVolumeName(volume);
        relPath = ValidatePath(relPath);
        var path = this.GetContainedPath(volume, relPath);
        if (!Directory.Exists(path))
        {
            throw new DirectoryNotFoundException("Storage directory not found");
        }

        fileName = ValidateFileName(fileName);
        path = this.GetContainedPath(volume, relPath, fileName);
        if (!File.Exists(path))
        {
            this._log.LogError("Storage file not found");
            throw new FileNotFoundException("Storage file not found");
        }

        this._log.LogTrace("Storage file exists, reading {FileName}", fileName);
        byte[] content = await File.ReadAllBytesAsync(path, cancellationToken).ConfigureAwait(false);
        this._log.LogTrace("Storage file size: {Size} bytes", content.Length);
        return new BinaryData(content);
    }

    /// <inheritdoc />
    public Task<StreamableFileContent> ReadFileInfoAsync(string volume, string relPath, string fileName, CancellationToken cancellationToken = default)
    {
        volume = ValidateVolumeName(volume);
        relPath = ValidatePath(relPath);
        var path = this.GetContainedPath(volume, relPath);
        if (!Directory.Exists(path))
        {
            throw new DirectoryNotFoundException("Storage directory not found");
        }

        fileName = ValidateFileName(fileName);
        path = this.GetContainedPath(volume, relPath, fileName);
        if (!File.Exists(path))
        {
            this._log.LogError("Storage file not found");
            throw new FileNotFoundException("Storage file not found");
        }

        this._log.LogTrace("Storage file exists, reading {FileName}", fileName);
        FileInfo info = new(path);
        var fileType = this._mimeTypeDetection.GetFileType(fileName);
        Task<Stream> AsyncStreamDelegate() => Task.FromResult<Stream>(info.OpenRead());
        StreamableFileContent result = new(fileName, info.Length, fileType, info.LastWriteTimeUtc, AsyncStreamDelegate);

        this._log.LogTrace("Storage file size: {Size} bytes", info.Length);
        return Task.FromResult<StreamableFileContent>(result);
    }

    /// <inheritdoc />
    public async Task<string> ReadFileAsTextAsync(string volume, string relPath, string fileName, CancellationToken cancellationToken = default)
    {
        return (await this.ReadFileAsBinaryAsync(volume: volume, relPath: relPath, fileName: fileName, cancellationToken).ConfigureAwait(false))
            .ToString();
    }

    /// <inheritdoc />
    public Task<IEnumerable<string>> GetAllFileNamesAsync(string volume, string relPath, CancellationToken cancellationToken = default)
    {
        volume = ValidateVolumeName(volume);
        relPath = ValidatePath(relPath);
        var path = this.GetContainedPath(volume, relPath);
        if (!Directory.Exists(path))
        {
            throw new DirectoryNotFoundException("Storage directory not found");
        }

        var result = new List<string>();
        string[] fileEntries = Directory.GetFiles(path);
        foreach (string rawName in fileEntries)
        {
            var fileName = rawName;
            if (fileName.StartsWith(path, StringComparison.OrdinalIgnoreCase))
            {
                fileName = rawName.Substring(path.Length).Trim('/').Trim('\\');
            }

            // Note: the name doesn't include the path
            // Note: the list doesn't include files in sub dirs
            result.Add(fileName);
        }

        return Task.FromResult((IEnumerable<string>)result);
    }

    /// <inheritdoc />
    public Task<bool> FileExistsAsync(string volume, string relPath, string fileName, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(fileName)) { return Task.FromResult(false); }

        volume = ValidateVolumeName(volume);
        relPath = ValidatePath(relPath);
        fileName = ValidateFileName(fileName);
        var path = this.GetContainedPath(volume, relPath, fileName);
        return Task.FromResult(File.Exists(path));
    }

    /// <inheritdoc />
    public Task DeleteFileAsync(string volume, string relPath, string fileName, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(fileName)) { return Task.CompletedTask; }

        volume = ValidateVolumeName(volume);
        relPath = ValidatePath(relPath);
        fileName = ValidateFileName(fileName);
        var path = this.GetContainedPath(volume, relPath, fileName);
        this._log.LogDebug("Deleting storage file {FileName}", fileName);
        if (File.Exists(path)) { File.Delete(path); }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public async Task<IDictionary<string, string>> ReadAllFilesAsTextAsync(string volume, string relPath, CancellationToken cancellationToken = default)
    {
        volume = ValidateVolumeName(volume);
        relPath = ValidatePath(relPath);
        var path = this.GetContainedPath(volume, relPath);
        if (!Directory.Exists(path))
        {
            throw new DirectoryNotFoundException("Storage directory not found");
        }

        var result = new Dictionary<string, string>();
        string[] fileEntries = Directory.GetFiles(path);
        foreach (string fileName in fileEntries)
        {
            result[fileName] = new BinaryData(await File.ReadAllBytesAsync(fileName, cancellationToken).ConfigureAwait(false)).ToString();
        }

        return result;
    }

    #endregion

    #region private

    private static string ValidateVolumeName(string volume)
    {
        return string.IsNullOrEmpty(volume) ? DefaultVolumeName : Document.ValidateId(volume);
    }

    private static string ValidatePath(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        if (Path.IsPathRooted(path) || path.IndexOfAny(['\0', '\r', '\n', '\t', '\\', '\u2044', '\u2215', '\u29F8', '\u29F9', '\uFE68', '\uFF0F', '\uFF3C']) >= 0)
        {
            throw new ArgumentException("The relative storage path is invalid", nameof(path));
        }

        foreach (string component in path.Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            if (component is "." or "..")
            {
                throw new ArgumentException("The relative storage path contains a traversal component", nameof(path));
            }
        }

        return path;
    }

    private static string ValidateFileName(string fileName)
    {
        ArgumentException.ThrowIfNullOrEmpty(fileName);
        if (fileName is "." or ".." || Path.IsPathRooted(fileName) || fileName.IndexOfAny(
            ['/', '\\', '\0', '\r', '\n', '\t', ':', '\u2044', '\u2215', '\u29F8', '\u29F9', '\uFE68', '\uFF0F', '\uFF3C']) >= 0)
        {
            throw new ArgumentException("The storage file name is invalid", nameof(fileName));
        }

        return fileName;
    }

    private string GetContainedPath(params string[] components)
    {
        string candidate = Path.GetFullPath(Path.Combine([this._dataPath, .. components]));
        string rootPrefix = this._dataPath.EndsWith(Path.DirectorySeparatorChar)
            ? this._dataPath
            : this._dataPath + Path.DirectorySeparatorChar;

        StringComparison comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        if (!candidate.StartsWith(rootPrefix, comparison))
        {
            throw new ArgumentException("The storage path is outside the configured root");
        }

        this.EnsureNoReparsePoint(candidate);
        return candidate;
    }

    private void EnsureNoReparsePoint(string candidate)
    {
        string relative = Path.GetRelativePath(this._dataPath, candidate);
        string current = this._dataPath;
        foreach (string component in relative.Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries))
        {
            current = Path.Combine(current, component);
            if (File.Exists(current) || Directory.Exists(current))
            {
                if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                {
                    throw new IOException("Storage paths cannot traverse symbolic links or reparse points");
                }
            }
        }
    }

    private void CreateDirectory(string path)
    {
        if (string.IsNullOrEmpty(path) || Directory.Exists(path))
        {
            return;
        }

        this._log.LogDebug("Creating storage directory");
        Directory.CreateDirectory(path);
    }

    #endregion

#pragma warning restore CA1031
}
