namespace LightWeight.BodyMetrics.Infrastructure.Storage;

/// <summary>Configuration for local-disk encrypted progress photo storage</summary>
public sealed class PhotoStorageOptions
{
    public const string SectionName = "PhotoStorage";

    /// <summary>Root directory where encrypted .thumb and .view files are stored</summary>
    public string RootPath { get; set; } = Path.Combine(AppContext.BaseDirectory, "data", "photos");
}
