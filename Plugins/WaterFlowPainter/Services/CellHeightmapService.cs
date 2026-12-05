using CreationEditor.Skyrim;
using Mutagen.Bethesda.Skyrim;
using SkiaSharp;
using WaterFlowPainter.Model;
namespace WaterFlowPainter.Services;

/// <summary>
/// Parses the landscape of a cell and computes which parts are above the cell's water level.
/// </summary>
public sealed class CellHeightmapService {
    /// <summary>
    /// Builds a 64x64 alpha mask of the cell where land above the water level is opaque.
    /// Returns null if the cell has no landscape or no water level.
    /// </summary>
    public SKBitmap? GetLandMask(ICellGetter cell) {
        var heightmap = cell.GetHeightmap();
        if (heightmap is null) return null;

        var waterHeight = cell.WaterHeight;
        if (waterHeight is null or float.MaxValue) return null;

        var mask = new SKBitmap(FlowmapData.Size, FlowmapData.Size, SKColorType.Bgra8888, SKAlphaType.Unpremul);
        var pixels = new byte[FlowmapData.PixelCount * 4];
        for (var y = 0; y < FlowmapData.Size; y++) {
            for (var x = 0; x < FlowmapData.Size; x++) {
                // Map the pixel to the nearest landscape vertex (33 vertices span the cell).
                // Mask row 0 is north, the vertex Y of the heightmap grows northwards from 0 = south.
                var vertexX = Math.Min(CellExtension.LandscapeVertexCount - 1,
                    (int) MathF.Round(x * (CellExtension.LandscapeVertexCount - 1) / (float) (FlowmapData.Size - 1)));
                var vertexY = Math.Min(CellExtension.LandscapeVertexCount - 1,
                    CellExtension.LandscapeVertexCount - 1 - (int) MathF.Round(y * (CellExtension.LandscapeVertexCount - 1) / (float) (FlowmapData.Size - 1)));

                var index = (y * FlowmapData.Size + x) * 4;
                if (heightmap[vertexX, vertexY] > waterHeight.Value) {
                    pixels[index + 0] = 60;
                    pixels[index + 1] = 90;
                    pixels[index + 2] = 120;
                    pixels[index + 3] = 255;
                }
            }
        }

        fixed (byte* source = pixels) {
            Buffer.MemoryCopy(source, (void*) mask.GetPixels(), pixels.Length, pixels.Length);
        }

        return mask;
    }
}
