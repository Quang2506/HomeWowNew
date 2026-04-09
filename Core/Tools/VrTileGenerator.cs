using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;

namespace Core.Tools
{
    public class VrTileGenerator
    {
        public static void Generate(string inputImage, string outputFolder, int cubeResolution = 4096, int tile = 512)
        {
            if (!Directory.Exists(outputFolder))
                Directory.CreateDirectory(outputFolder);


            using (var img = new Bitmap(inputImage))
            {
                int levels = (int)Math.Log(cubeResolution / tile, 2) + 1;

                for (int level = 1; level <= levels; level++)
                {
                    int size = (int)Math.Pow(2, level) * tile;

                    var levelFolder = Path.Combine(outputFolder, level.ToString());

                    Directory.CreateDirectory(levelFolder);

                    for (int face = 0; face < 6; face++)
                    {
                        for (int y = 0; y < size / tile; y++)
                        {
                            for (int x = 0; x < size / tile; x++)
                            {
                                var tileBmp = new Bitmap(tile, tile);

                                using (var g = Graphics.FromImage(tileBmp))
                                {
                                    g.DrawImage(img,
                                    new Rectangle(0, 0, tile, tile),
                                    new Rectangle(x * tile, y * tile, tile, tile),
                                    GraphicsUnit.Pixel);
                                }

                                var file = Path.Combine(levelFolder, $"{face}_{y}_{x}.jpg");

                                tileBmp.Save(file, ImageFormat.Jpeg);

                                tileBmp.Dispose();
                            }
                        }
                    }
                }
            }
        }
    }


}
