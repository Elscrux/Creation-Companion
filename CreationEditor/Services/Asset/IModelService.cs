using CreationEditor.Services.DataSource;
namespace CreationEditor.Services.Asset;

public interface IModelService {
    bool HasCollision(DataSourceFileLink fileLink);
    IEnumerable<string> GetMisalignedPaths(DataSourceFileLink fileLink);

    /// <summary>
    /// Calculates the axis aligned bounding box of the model, from the minimum and maximum of its vertices.
    /// </summary>
    /// <param name="fileLink">File link of the model</param>
    /// <returns>Bounds of the model, or null when the model could not be read</returns>
    ModelBounds? GetBounds(DataSourceFileLink fileLink);
}
