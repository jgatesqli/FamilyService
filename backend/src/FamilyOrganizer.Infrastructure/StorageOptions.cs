namespace FamilyOrganizer.Infrastructure;

/// <summary>Where uploaded files and keys are kept. In Docker this is the /data volume.</summary>
public class StorageOptions
{
    public string DataPath { get; set; } = "data";

    public string PhotosPath => Path.Combine(DataPath, "photos");
    public string RecipePhotosPath => Path.Combine(DataPath, "recipe-photos");
    public string KeysPath => Path.Combine(DataPath, "keys");
}
