using System.Collections.Concurrent;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Processing;

internal class Program
{
    private static int Main(string[] args)
    {
        string baseDir = Directory.GetCurrentDirectory();
        string inputDir = args.Length > 0 ? args[0] : Path.Combine(baseDir, "input");
        string outputDir = args.Length > 1 ? args[1] : Path.Combine(baseDir, "output");
        int thumbWidth = 150;
        int thumbHeight = 150;
        int maxDegreeOfParallelism = Environment.ProcessorCount; 

        Console.WriteLine($"Input dir:  {inputDir}");
        Console.WriteLine($"Output dir: {outputDir}");
        Console.WriteLine($"Thumb size: {thumbWidth}x{thumbHeight}");
        Console.WriteLine($"Parallelism: {maxDegreeOfParallelism}\n");

        if (!Directory.Exists(inputDir))
        {
            Console.WriteLine("Input directory does not exist. Create an 'input' folder and add images.");
            return 1;
        }

        Directory.CreateDirectory(outputDir);

        var allowedExt = new[] { ".jpg", ".jpeg", ".png", ".bmp", ".gif", ".webp", ".tiff" };
        var files = Directory.EnumerateFiles(inputDir, "*.*", SearchOption.TopDirectoryOnly)
                             .Where(f => allowedExt.Contains(Path.GetExtension(f).ToLowerInvariant()))
                             .ToArray();

        if (files.Length == 0)
        {
            Console.WriteLine("No supported image files found in input directory.");
            return 1;
        }

        var options = new ParallelOptions
        {
            MaxDegreeOfParallelism = maxDegreeOfParallelism,
            CancellationToken = CancellationToken.None
        };

        int total = files.Length;
        int processed = 0;
        var sw = System.Diagnostics.Stopwatch.StartNew();

        var partitioner = Partitioner.Create(files, true);

        Parallel.ForEach(partitioner, options, filePath =>
        {
            try
            {
                using var inStream = File.OpenRead(filePath);
                using var image = Image.Load(inStream); // ImageSharp v3+; no out format

                image.Mutate(x => x.AutoOrient());

                var resizeOptions = new SixLabors.ImageSharp.Processing.ResizeOptions
                {
                    Size = new SixLabors.ImageSharp.Size(thumbWidth, thumbHeight),
                    Mode = SixLabors.ImageSharp.Processing.ResizeMode.Max
                };

                image.Mutate(x => x.Resize(resizeOptions));

                string fileName = Path.GetFileNameWithoutExtension(filePath);
                string ext = Path.GetExtension(filePath);
                string finalOutputPath = Path.Combine(outputDir, $"{fileName}_thumb{ext}");

                string tempOutputPath = Path.Combine(outputDir, Guid.NewGuid().ToString() + ext);

                image.Save(tempOutputPath);

                if (File.Exists(finalOutputPath))
                {
                    File.Delete(finalOutputPath);
                }

                File.Move(tempOutputPath, finalOutputPath);

                int done = Interlocked.Increment(ref processed);
                Console.WriteLine($"[{done}/{total}] ✓ {Path.GetFileName(filePath)} -> {Path.GetFileName(finalOutputPath)}");
            }
            catch (Exception ex)
            {
                int done = Interlocked.Increment(ref processed);
                Console.WriteLine($"[{done}/{total}] ✗ {Path.GetFileName(filePath)} failed: {ex.Message}");
            }
        });

        sw.Stop();
        Console.WriteLine($"\nFinished. Processed {total} files in {sw.Elapsed.TotalSeconds:F1}s");
        return 0;
    }
}
