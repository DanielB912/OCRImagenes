using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Globalization;
using System.Collections.Generic;
using System.Threading.Tasks;
using Tesseract;

class Program
{
    static async Task Main(string[] args)
    {
        if (args.Length < 3)
        {
            Console.WriteLine("Uso: dotnet run -- <carpeta_imgs> <tipo> <tolerancia>");
            Console.WriteLine("Ejemplo: dotnet run -- ./imgs factura 0.05");
            return;
        }

        string folder = args[0];
        string tipo = args[1].ToLower();
        double tol = double.Parse(args[2], CultureInfo.InvariantCulture);

        if (!Directory.Exists(folder))
        {
            Console.WriteLine($"ERROR: No existe la carpeta {folder}");
            return;
        }

        var ocr = new TesseractOcrService();
        var files = Directory.GetFiles(folder)
            .Where(f => f.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase) ||
                        f.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
            .ToList();

        var results = new List<VerificationResult>();

        foreach (var file in files)
        {
            try
            {
                string text = await ocr.ExtractTextAsync(file);

                VerificationResult result;
                if (tipo == "factura")
                {
                    result = InvoiceVerifier.Verify(text, tol);
                }
                else if (tipo == "notas")
                {
                    result = GradesVerifier.Verify(text, tol);
                }
                else
                {
                    result = new VerificationResult
                    {
                        FileName = Path.GetFileName(file),
                        Status = "ERROR",
                        Message = $"Tipo no soportado: {tipo}"
                    };
                }

                result.FileName = Path.GetFileName(file);
                results.Add(result);
            }
            catch (Exception ex)
            {
                results.Add(new VerificationResult
                {
                    FileName = Path.GetFileName(file),
                    Status = "ERROR",
                    Message = ex.Message
                });
            }
        }

        string reportPath = Path.Combine(folder, "resultado.csv");
        File.WriteAllText(reportPath, CsvExporter.ToCsv(results));

        Console.WriteLine($"✅ Reporte generado en: {reportPath}");
    }
}

class VerificationResult
{
    public string FileName { get; set; } = "";
    public string Status { get; set; } = "";
    public string Message { get; set; } = "";
    public decimal? Declared { get; set; }
    public decimal? Computed { get; set; }
}

// ===== OCR con Tesseract =====
class TesseractOcrService
{
    public async Task<string> ExtractTextAsync(string imagePath)
    {
        return await Task.Run(() =>
        {
            using var engine = new TesseractEngine(@"./tessdata", "eng", EngineMode.Default);
            using var img = Pix.LoadFromFile(imagePath);
            using var page = engine.Process(img);
            return page.GetText();
        });
    }
}

// ===== Verificador de facturas =====
// ===== Verificador de facturas mejorado =====
static class InvoiceVerifier
{
    public static VerificationResult Verify(string ocrText, double tol)
    {
        var lines = ocrText.Split('\n')
                           .Select(l => l.Trim())
                           .Where(l => l.Length > 0)
                           .ToList();

        decimal sum = 0;
        decimal? declared = null;

        foreach (var line in lines)
        {
            string lower = line.ToLower();

            // Si es línea de total → lo usamos como declarado
            if (lower.Contains("total"))
            {
                var nums = ExtractAmounts(line);
                if (nums.Count > 0)
                    declared = nums.Max();
            }
            // Si contiene palabras que NO son montos → saltar
            else if (lower.Contains("iban") || lower.Contains("tax") || lower.Contains("id") ||
                     lower.Contains("tel") || lower.Contains("phone") || lower.Contains("date") ||
                     lower.Contains("vat") || lower.Contains("gross") || lower.Contains("net"))
            {
                continue;
            }
            else
            {
                // Tomar último número de la línea como precio
                var nums = ExtractAmounts(line);
                if (nums.Count > 0)
                    sum += nums.Last();
            }
        }

        if (declared == null)
        {
            return new VerificationResult
            {
                Status = "WARN",
                Message = "No se encontró total declarado"
            };
        }

        bool ok = AlmostEqual(sum, declared.Value, tol);
        return new VerificationResult
        {
            Status = ok ? "OK" : "FAIL",
            Message = ok ? "TOTAL correcto" : $"TOTAL incorrecto",
            Declared = declared,
            Computed = sum
        };
    }

    // Solo aceptar montos con 2 decimales
    private static List<decimal> ExtractAmounts(string line)
    {
        var rx = new Regex(@"\d+[.,]\d{2}"); // solo números con 2 decimales
        var matches = rx.Matches(line);

        var list = new List<decimal>();
        foreach (Match m in matches)
        {
            string norm = m.Value.Replace(",", ".");
            if (decimal.TryParse(norm, NumberStyles.Any, CultureInfo.InvariantCulture, out var v))
            {
                if (v > 0 && v < 100000) // monto razonable (< 100k)
                    list.Add(v);
            }
        }
        return list;
    }

    private static bool AlmostEqual(decimal a, decimal b, double tol) =>
        Math.Abs(a - b) <= (decimal)tol * Math.Max(Math.Abs(a), Math.Abs(b));
}

// ===== Verificador de notas =====
static class GradesVerifier
{
    public static VerificationResult Verify(string ocrText, double tol)
    {
        var nums = Regex.Matches(ocrText, @"[0-9]+([.,][0-9]{1,2})?")
                        .Select(m => decimal.Parse(m.Value.Replace(",", "."), CultureInfo.InvariantCulture))
                        .ToList();

        if (nums.Count == 0)
        {
            return new VerificationResult
            {
                Status = "WARN",
                Message = "No se encontraron notas"
            };
        }

        decimal? declared = nums.Last();
        decimal computed = nums.Count > 1 ? nums.Take(nums.Count - 1).Average() : declared.Value;

        bool ok = AlmostEqual(computed, declared.Value, tol);

        return new VerificationResult
        {
            Status = ok ? "OK" : "FAIL",
            Message = ok ? "PROMEDIO correcto" : "PROMEDIO incorrecto",
            Declared = declared,
            Computed = computed
        };
    }

    private static bool AlmostEqual(decimal a, decimal b, double tol) =>
        Math.Abs(a - b) <= (decimal)tol * Math.Max(Math.Abs(a), Math.Abs(b));
}

// ===== Exportador a CSV =====
static class CsvExporter
{
    public static string ToCsv(IEnumerable<VerificationResult> results)
    {
        var sb = new StringBuilder();
        sb.AppendLine("Archivo,Estado,Mensaje,Declarado,Calculado");

        foreach (var r in results)
        {
            sb.AppendLine($"{r.FileName},{r.Status},{r.Message},{r.Declared?.ToString(CultureInfo.InvariantCulture) ?? "-"}, {r.Computed?.ToString(CultureInfo.InvariantCulture) ?? "-"}");
        }

        return sb.ToString();
    }
}
