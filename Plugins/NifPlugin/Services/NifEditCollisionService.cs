using NiflySharp;
using NiflySharp.Blocks;
namespace NifPlugin.Services;

public sealed class NifEditCollisionService {
    public bool HasCollisionBlock(INiObject block) => block switch {
        bhkCompressedMeshShape => true,
        _ => false,
    };

    public void SetRadius(INiObject block, float radius) {
        switch (block) {
            case bhkCompressedMeshShape compressedMeshShape:
                SetRadius(compressedMeshShape, radius);
                break;
        }
    }

    private static void SetRadius(bhkCompressedMeshShape compressedMeshShape, float radius) {
        compressedMeshShape.Radius = radius;
        compressedMeshShape.RadiusCopy = radius;
    }

    public float GetRadius(INiObject block) {
        return block switch {
            bhkCompressedMeshShape compressedMeshShape => compressedMeshShape.Radius,
            _ => throw new NotImplementedException(),
        };
    }
}
