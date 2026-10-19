using System;
using System.IO;
using System.Text.Json;

namespace Spark.ProjectFormat;

/// <summary>Reads and writes <c>*.sparkproj</c>.</summary>
public sealed class ProjectSerializer
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    public ProjectFile Load(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if (!File.Exists(path)) throw new FileNotFoundException($"Project file not found: {path}", path);

        ProjectFile project = JsonSerializer.Deserialize<ProjectFile>(File.ReadAllText(path), JsonOptions)
            ?? throw new InvalidDataException($"Project '{path}' deserialised to null.");

        if (project.Format > SparkFile.CurrentFormat)
            throw new InvalidDataException(
                $"Project '{path}' uses format {project.Format}; this build of Spark reads up to {SparkFile.CurrentFormat}.");

        return project;
    }

    public void Save(ProjectFile project, string path)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        string? directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);

        File.WriteAllText(path, JsonSerializer.Serialize(project, JsonOptions));
    }

    /// <summary>
    /// Locates the <c>*.sparkproj</c> in a folder, searching upward the way <c>git</c> finds a repo.
    /// Returns null when the folder is not inside a Spark project.
    /// </summary>
    public static string? FindProjectFile(string startDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(startDirectory);

        DirectoryInfo? directory = new DirectoryInfo(startDirectory);
        while (directory is not null)
        {
            foreach (FileInfo file in directory.EnumerateFiles("*" + SparkFile.ProjectExtension))
                return file.FullName;

            directory = directory.Parent;
        }

        return null;
    }
}
