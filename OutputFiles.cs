using System;
using System.IO;

namespace CUP;

internal sealed class OutputFiles
{
    private readonly string parserPath;
    private readonly string symbolsPath;
    private readonly bool force;

    public OutputFiles(string directory, string parserName, string symbolsName, string inputPath, bool force)
    {
        this.force = force;
        parserPath = OutputPath(directory, parserName);
        symbolsPath = OutputPath(directory, symbolsName);
        if (StringComparer.OrdinalIgnoreCase.Equals(parserPath, symbolsPath))
            throw new ArgumentException("Parser and symbol classes must have distinct filenames.");

        foreach (var path in new[] { parserPath, symbolsPath })
        {
            if (StringComparer.OrdinalIgnoreCase.Equals(path, Path.GetFullPath(inputPath)))
                throw new IOException($"Output '{path}' would replace the input grammar.");
            if (Directory.Exists(path))
                throw new IOException($"Output '{path}' is a directory.");
            if (!CanReplace(path) && File.Exists(path))
                throw new IOException($"Refusing to overwrite '{path}'. Use -destdir, choose different names, or use -force to regenerate.");
        }
        Directory.CreateDirectory(directory);
    }

    private static string OutputPath(string directory, string name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Contains('/') || name.Contains('\\') || name.Contains(':'))
            throw new ArgumentException($"Expected a class name, got '{name}'. Use -destdir for the directory.");
        return Path.GetFullPath(Path.Combine(directory, name + ".cs"));
    }

    // Preserve replacement of custom-named outputs in existing build scripts.
    private bool CanReplace(string path)
    {
        var file = Path.GetFileName(path);
        return force || !(file.Equals("parser.cs", StringComparison.OrdinalIgnoreCase)
            || file.Equals("sym.cs", StringComparison.OrdinalIgnoreCase));
    }

    public void Write(Action<StreamWriter, StreamWriter> emit)
    {
        // Finish and flush both files before touching either destination.
        var suffix = $".{Guid.NewGuid():N}.tmp";
        var parserTemp = parserPath + suffix;
        var symbolsTemp = symbolsPath + suffix;
        var backup = parserTemp + ".bak";
        try
        {
            using (var parser = new StreamWriter(File.Open(parserTemp, FileMode.CreateNew)))
            using (var symbols = new StreamWriter(File.Open(symbolsTemp, FileMode.CreateNew)))
                emit(parser, symbols);

            bool replace = CanReplace(parserPath) && File.Exists(parserPath);
            if (replace)
                File.Replace(parserTemp, parserPath, backup);
            else
                File.Move(parserTemp, parserPath);

            try
            {
                File.Move(symbolsTemp, symbolsPath, CanReplace(symbolsPath));
            }
            catch
            {
                if (replace)
                    File.Move(backup, parserPath, overwrite: true);
                else
                    File.Delete(parserPath);
                throw;
            }
            if (replace)
                File.Delete(backup);
        }
        finally
        {
            File.Delete(parserTemp);
            File.Delete(symbolsTemp);
        }
    }
}
