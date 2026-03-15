using System;
using System.Drawing;
using System.Drawing.Imaging;
class Program
{
    static void Main()
    {
        using var bitmap = new Bitmap(4, 4);
        bitmap.SetPixel(0, 0, Color.Red);
        bitmap.Save("D:/Agents/CustomFoilSolver/.tmp-system-drawing-test.png", ImageFormat.Png);
        Console.WriteLine("ok");
    }
}
