using System.Numerics;
namespace CreationEditor.Services.Asset;

/// <summary>
/// Axis aligned bounding box of a model in model space.
/// </summary>
public readonly record struct ModelBounds(Vector3 Min, Vector3 Max);
