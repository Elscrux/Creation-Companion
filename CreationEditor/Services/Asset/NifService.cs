using System.Numerics;
using CreationEditor.Services.DataSource;
using CreationEditor.Services.Mutagen.References.Parser;
using Mutagen.Bethesda.Assets;
using Mutagen.Bethesda.Plugins.Exceptions;
using NiflySharp;
using NiflySharp.Blocks;
using NiflySharp.Structs;
using Serilog;
namespace CreationEditor.Services.Asset;

public sealed class NifService(
    ILogger logger,
    NifTextureParser nifTextureParser) : IModelService {
    public bool HasCollision(DataSourceFileLink fileLink) {
        if (!fileLink.Exists()) return false;

        try {
            using var fileStream = fileLink.ReadFileStream();

            var nif = new NifFile(fileStream);

            return nif.Blocks.OfType<bhkCollisionObject>().Any();
        } catch (Exception e) {
            logger.Here().Warning(e, "Failed to parse nif file {Path} for asset references", fileLink);
        }

        return false;
    }

    public ModelBounds? GetBounds(DataSourceFileLink fileLink) {
        if (!fileLink.Exists()) return null;

        try {
            using var fileStream = fileLink.ReadFileStream();
            var nif = new NifFile(fileStream);
            nif.LinkGeometryData();

            var min = new Vector3(float.MaxValue);
            var max = new Vector3(float.MinValue);
            var hasBounds = false;

            foreach (var shape in nif.GetShapes()) {
                // BS geometry carries its vertices inline, all other geometries in a separate data block
                var vertices = shape switch {
                    BSTriShape bsTriShape => bsTriShape.VertexPositions,
                    NiGeometry geometry => geometry.GeometryData?.Vertices,
                    _ => null,
                };
                if (vertices is null || vertices.Count == 0) continue;

                // The vertices are in the shape's local space, so collapse the transform chain up to the
                // root node into one transform and apply it to every vertex to get model space
                var transform = ComposedTransform.Identity;
                if (shape is NiAVObject shapeObject) transform = transform.Compose(shapeObject);

                var parent = nif.GetParentNode(shape);
                while (parent is not null) {
                    transform = transform.Compose(parent);
                    parent = nif.GetParentNode(parent);
                }

                foreach (var vertex in vertices) {
                    var point = transform.Apply(vertex);
                    min = Vector3.Min(min, point);
                    max = Vector3.Max(max, point);
                    hasBounds = true;
                }
            }

            return hasBounds ? new ModelBounds(min, max) : null;
        } catch (Exception e) {
            logger.Here().Warning(e, "Failed to parse nif file {Path} for bounds", fileLink);
            return null;
        }
    }

    /// <summary>
    /// A node hierarchy transform collapsed into a single scale, rotation and translation, following
    /// nifly's column vector convention: translation + rotation * (point * scale).
    /// </summary>
    private readonly struct ComposedTransform(float scale, Matrix33 rotation, Vector3 translation) {
        public static ComposedTransform Identity { get; } = new(1f, new Matrix33 { M11 = 1f, M22 = 1f, M33 = 1f }, Vector3.Zero);

        /// <summary>
        /// Returns the transform that applies this transform first and the node's transform after it.
        /// </summary>
        public ComposedTransform Compose(NiAVObject node) {
            var nodeRotation = node.Rotation;
            var nodeScale = node.Scale;
            var nodeTranslation = node.Translation;
            return new ComposedTransform(
                nodeScale * scale,
                Multiply(nodeRotation, rotation),
                new Vector3(
                    nodeRotation.M11 * (nodeScale * translation.X) + nodeRotation.M12 * (nodeScale * translation.Y) + nodeRotation.M13 * (nodeScale * translation.Z) + nodeTranslation.X,
                    nodeRotation.M21 * (nodeScale * translation.X) + nodeRotation.M22 * (nodeScale * translation.Y) + nodeRotation.M23 * (nodeScale * translation.Z) + nodeTranslation.Y,
                    nodeRotation.M31 * (nodeScale * translation.X) + nodeRotation.M32 * (nodeScale * translation.Y) + nodeRotation.M33 * (nodeScale * translation.Z) + nodeTranslation.Z));
        }

        public Vector3 Apply(Vector3 point) {
            var scaled = point * scale;
            return new Vector3(
                rotation.M11 * scaled.X + rotation.M12 * scaled.Y + rotation.M13 * scaled.Z + translation.X,
                rotation.M21 * scaled.X + rotation.M22 * scaled.Y + rotation.M23 * scaled.Z + translation.Y,
                rotation.M31 * scaled.X + rotation.M32 * scaled.Y + rotation.M33 * scaled.Z + translation.Z);
        }

        private static Matrix33 Multiply(Matrix33 a, Matrix33 b) => new() {
            M11 = a.M11 * b.M11 + a.M12 * b.M21 + a.M13 * b.M31,
            M12 = a.M11 * b.M12 + a.M12 * b.M22 + a.M13 * b.M32,
            M13 = a.M11 * b.M13 + a.M12 * b.M23 + a.M13 * b.M33,
            M21 = a.M21 * b.M11 + a.M22 * b.M21 + a.M23 * b.M31,
            M22 = a.M21 * b.M12 + a.M22 * b.M22 + a.M23 * b.M32,
            M23 = a.M21 * b.M13 + a.M22 * b.M23 + a.M23 * b.M33,
            M31 = a.M31 * b.M11 + a.M32 * b.M21 + a.M33 * b.M31,
            M32 = a.M31 * b.M12 + a.M32 * b.M22 + a.M33 * b.M32,
            M33 = a.M31 * b.M13 + a.M32 * b.M23 + a.M33 * b.M33,
        };
    }

    public IEnumerable<string> GetMisalignedPaths(DataSourceFileLink fileLink) {
        using var stream = fileLink.ReadFileStream();
        if (stream is null) yield break;

        foreach (var textureString in nifTextureParser.ParseFileTextureStrings(stream, fileLink)) {
            string? misalignedPath = null;

            try {
                _ = new DataRelativePath(textureString);
            } catch (AssetPathMisalignedException e) {
                misalignedPath = e.Path;
            }

            if (misalignedPath is not null) {
                yield return misalignedPath;
            }
        }
    }
}
