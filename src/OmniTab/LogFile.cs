using System;
using System.IO;
using System.Text;

namespace OmniTab;

/// <summary>
/// The user's copy's log, <c>%LOCALAPPDATA%\OmniTab\omnitab.log</c>: what a console would
/// show (App sends Console's output here). Each start moves the last log to omnitab.old.log,
/// and so does a log past 1 MB, so the two stay near 2 MB together. Written on the app's
/// thread (and at a crash), never by the keyboard hook, which must answer Windows in time.
/// </summary>
internal sealed class LogFile : TextWriter
{
    private const long MaxBytes = 1024 * 1024;

    // With a BOM, so PowerShell 5.1's Get-Content reads window titles in any script as UTF-8.
    private static readonly Encoding Utf8WithBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true);

    private readonly string _path;
    private readonly string _oldPath;
    private StreamWriter? _writer;
    private long _moveAt;

    private LogFile(string folder)
    {
        _path = Path.Combine(folder, "omnitab.log");
        _oldPath = Path.Combine(folder, "omnitab.old.log");
        StartNew();
    }

    /// <summary>The log's folder.</summary>
    public static string Folder { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OmniTab");

    public override Encoding Encoding => Utf8WithBom;

    /// <summary>A new log, the last one kept as omnitab.old.log. Never throws: without a log, nothing is written.</summary>
    public static TextWriter Open()
    {
        try
        {
            Directory.CreateDirectory(Folder);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return Null;
        }

        return new LogFile(Folder);
    }

    public override void Write(char value)
    {
        Try(writer => writer.Write(value));
    }

    public override void Write(string? value)
    {
        Try(writer => writer.Write(value));
    }

    public override void Write(char[] buffer, int index, int count)
    {
        Try(writer => writer.Write(buffer, index, count));
    }

    public override void WriteLine()
    {
        Try(writer => writer.WriteLine());
        MoveIfFull();
    }

    public override void WriteLine(string? value)
    {
        Try(writer => writer.WriteLine(value));
        MoveIfFull();
    }

    public override void Flush()
    {
        Try(writer => writer.Flush());
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            CloseWriter();
        }

        base.Dispose(disposing);
    }

    // A log that can't be written (a full disk) stops, rather than ending OmniTab.
    private void Try(Action<StreamWriter> write)
    {
        if (_writer == null)
        {
            return;
        }

        try
        {
            write(_writer);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            CloseWriter();
        }
    }

    private void CloseWriter()
    {
        try
        {
            _writer?.Dispose();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Its last flush failed: those lines are lost.
        }

        _writer = null;
    }

    // Only after a whole line, so a line is never split between the two files.
    private void MoveIfFull()
    {
        if (_writer != null && _writer.BaseStream.Position >= _moveAt)
        {
            StartNew();
        }
    }

    // The log so far becomes the old one, and a new one starts. When it can't be moved (a
    // program holds it open without allowing that), it's written on, and moved at its next MB.
    private void StartNew()
    {
        CloseWriter();
        try
        {
            File.Move(_path, _oldPath, overwrite: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // None yet (FileNotFoundException is an IOException too), or held open.
        }

        try
        {
            // Others may read it while it's written, e.g. Get-Content -Wait.
            FileStream stream = new(_path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
            _writer = new StreamWriter(stream, Utf8WithBom) { AutoFlush = true };
            _moveAt = stream.Position + MaxBytes;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Nothing is written from here on.
        }
    }
}
