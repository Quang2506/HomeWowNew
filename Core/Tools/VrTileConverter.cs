using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;

namespace Core.Tools
{
    public class VrTileConverter
    {
        public static void Convert(string input, string output, int tile = 512)
        {
            if (!Directory.Exists(output))
                Directory.CreateDirectory(output);


            using (var img = new Bitmap(input))
            {
                int width = img.Width;
                int height = img.Height;

                int level = 1;

                while (width > tile)
                {
                    var levelDir = Path.Combine(output, level.ToString());

                    Directory.CreateDirectory(levelDir);

                    for (int y = 0; y < height; y += tile)
                    {
                        for (int x = 0; x < width; x += tile)
                        {
                            var bmp = new Bitmap(tile, tile);

                            using (var g = Graphics.FromImage(bmp))
                            {
                                g.DrawImage(img,
                                new Rectangle(0, 0, tile, tile),
                                new Rectangle(x, y, tile, tile),
                                GraphicsUnit.Pixel);
                            }

                            bmp.Save(Path.Combine(levelDir, $"{y / tile}_{x / tile}.jpg"), ImageFormat.Jpeg);
                        }
                    }

                    width /= 2;
                    height /= 2;

                    level++;
                }
            }
        }
    }


}
