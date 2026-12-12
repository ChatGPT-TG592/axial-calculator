using System.Runtime.InteropServices;
using System.Text.Json;

namespace Axial.MathCore.Net;

/// <summary>Native result of an evaluation (mirrors the C-ABI JSON).</summary>
public sealed class AxialResult
{
    public bool Ok { get; init; }
    public bool Exact { get; init; }
    public string Text { get; init; } = "";
    public double Approx { get; init; }
    public string Kind { get; init; } = "real";
    public int ParensFixed { get; init; }
    public string? ErrorKind { get; init; }
    public int ErrorPos { get; init; } = -1;
    public string? ErrorToken { get; init; }
    public string? ErrorMessage { get; init; }
    public string? ErrorHint { get; init; }
}

/// <summary>Result of a linear equation system solve.</summary>
public sealed class LinearSystemResult
{
    public bool Ok { get; init; }
    public int Status { get; init; }           // 0=Unique, 1=NoSolution, 2=Infinite, 3=Uncertain
    public string? X { get; init; }            // Solution x as string (exact rational)
    public string? Y { get; init; }            // Solution y as string (exact rational)
    public List<SolutionStep> Steps { get; init; } = new();
    public string? ErrorKind { get; init; }
    public int ErrorPos { get; init; }
    public string? ErrorToken { get; init; }
    public string? ErrorMessage { get; init; }
    public string? ErrorHint { get; init; }
}

/// <summary>A single step in the solution derivation.</summary>
public sealed class SolutionStep
{
    public int StepNumber { get; init; }
    public string Description { get; init; } = "";
    public string MathExpression { get; init; } = "";
    public string Method { get; init; } = "";   // "substitution" | "equating" | "addition"
}

public enum AxialAngleMode { Deg, Rad, Gon }

public enum LinearSolveMethod { Auto, Substitution, Equating, Addition }

public static class AxialNative
{
    private const string DllName = "axial_mathcore_dll.dll";

    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
    private static extern IntPtr axial_eval(IntPtr text, IntPtr optionsJson);

    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
    private static extern void axial_free(IntPtr p);

    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr axial_version();

    // Linear system solvers
    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
    private static extern IntPtr axial_solve_linear_system(
        IntPtr eq1, IntPtr eq2, IntPtr xVar, IntPtr yVar, IntPtr method);

    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
    private static extern IntPtr axial_solve_substitution(
        IntPtr eq1, IntPtr eq2, IntPtr xVar, IntPtr yVar);

    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
    private static extern IntPtr axial_solve_equating(
        IntPtr eq1, IntPtr eq2, IntPtr xVar, IntPtr yVar);

    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
    private static extern IntPtr axial_solve_addition(
        IntPtr eq1, IntPtr eq2, IntPtr xVar, IntPtr yVar);

    /// <summary>Core version string, e.g. "0.1.0".</summary>
    public static string Version()
    {
        IntPtr p = axial_version();
        return p == IntPtr.Zero ? "" : Marshal.PtrToStringUTF8(p) ?? "";
    }

    /// <summary>Evaluates an expression. Never throws on bad input.</summary>
    public static AxialResult Eval(string text, AxialAngleMode angle,
                                   IReadOnlyDictionary<string, double>? variables = null)
    {
        string options = BuildOptions(angle, variables);
        IntPtr tp = Marshal.StringToCoTaskMemUTF8(text);
        IntPtr op = Marshal.StringToCoTaskMemUTF8(options);
        IntPtr res = IntPtr.Zero;
        try
        {
            res = axial_eval(tp, op);
            if (res == IntPtr.Zero)
                return Fail("Internal", -1, "", "Kern antwortete nicht", "");
            string json = Marshal.PtrToStringUTF8(res) ?? "";
            return Parse(json);
        }
        catch (DllNotFoundException)
        {
            return Fail("Internal", -1, "", "Mathe-Kern (axial_mathcore_dll.dll) nicht gefunden",
                        "Build der Kern-DLL prüfen.");
        }
        catch (EntryPointNotFoundException)
        {
            return Fail("Internal", -1, "", "Mathe-Kern-ABI passt nicht zur DLL", "");
        }
        finally
        {
            if (res != IntPtr.Zero) axial_free(res);
            Marshal.FreeCoTaskMem(tp);
            Marshal.FreeCoTaskMem(op);
        }
    }

    /// <summary>Solves a 2x2 linear system with the specified method.</summary>
    /// <param name="eq1">Coefficients "a1,b1,c1" for a1*x + b1*y = c1</param>
    /// <param name="eq2">Coefficients "a2,b2,c2" for a2*x + b2*y = c2</param>
    /// <param name="method">Auto, Substitution (Einsetzungsverfahren), Equating (Gleichsetzungsverfahren), Addition (Additionsverfahren)</param>
    /// <param name="xVar">Variable name for x (default "x")</param>
    /// <param name="yVar">Variable name for y (default "y")</param>
    public static LinearSystemResult SolveLinearSystem(string eq1, string eq2,
                                                        LinearSolveMethod method = LinearSolveMethod.Auto,
                                                        string xVar = "x", string yVar = "y")
    {
        string methodStr = method switch
        {
            LinearSolveMethod.Substitution => "substitution",
            LinearSolveMethod.Equating => "equating",
            LinearSolveMethod.Addition => "addition",
            _ => "auto"
        };
        return SolveLinearSystemCore(eq1, eq2, xVar, yVar, methodStr);
    }

    /// <summary>Einsetzungsverfahren (Substitution Method) - Schritt für Schritt.</summary>
    public static LinearSystemResult SolveBySubstitution(string eq1, string eq2,
                                                          string xVar = "x", string yVar = "y")
        => SolveLinearSystemCore(eq1, eq2, xVar, yVar, "substitution");

    /// <summary>Gleichsetzungsverfahren (Equating Method) - Schritt für Schritt.</summary>
    public static LinearSystemResult SolveByEquating(string eq1, string eq2,
                                                      string xVar = "x", string yVar = "y")
        => SolveLinearSystemCore(eq1, eq2, xVar, yVar, "equating");

    /// <summary>Additionsverfahren / Eliminationsverfahren (Addition/Elimination Method) - Schritt für Schritt.</summary>
    public static LinearSystemResult SolveByAddition(string eq1, string eq2,
                                                      string xVar = "x", string yVar = "y")
        => SolveLinearSystemCore(eq1, eq2, xVar, yVar, "addition");

    private static LinearSystemResult SolveLinearSystemCore(string eq1, string eq2,
                                                             string xVar, string yVar,
                                                             string method)
    {
        IntPtr p1 = Marshal.StringToCoTaskMemUTF8(eq1);
        IntPtr p2 = Marshal.StringToCoTaskMemUTF8(eq2);
        IntPtr px = Marshal.StringToCoTaskMemUTF8(xVar);
        IntPtr py = Marshal.StringToCoTaskMemUTF8(yVar);
        IntPtr pm = Marshal.StringToCoTaskMemUTF8(method);
        IntPtr res = IntPtr.Zero;
        try
        {
            res = axial_solve_linear_system(p1, p2, px, py, pm);
            if (res == IntPtr.Zero)
                return LinearFail("Internal", -1, "", "Kern antwortete nicht", "");
            string json = Marshal.PtrToStringUTF8(res) ?? "";
            return ParseLinear(json);
        }
        catch (DllNotFoundException)
        {
            return LinearFail("Internal", -1, "", "Mathe-Kern (axial_mathcore_dll.dll) nicht gefunden", "");
        }
        catch (EntryPointNotFoundException)
        {
            return LinearFail("Internal", -1, "", "Mathe-Kern-ABI passt nicht zur DLL (neue Funktionen fehlen)", "");
        }
        finally
        {
            if (res != IntPtr.Zero) axial_free(res);
            Marshal.FreeCoTaskMem(p1);
            Marshal.FreeCoTaskMem(p2);
            Marshal.FreeCoTaskMem(px);
            Marshal.FreeCoTaskMem(py);
            Marshal.FreeCoTaskMem(pm);
        }
    }

    private static AxialResult Fail(string kind, int pos, string token, string msg, string hint)
        => new() { Ok = false, ErrorKind = kind, ErrorPos = pos, ErrorToken = token, ErrorMessage = msg, ErrorHint = hint };

    private static LinearSystemResult LinearFail(string kind, int pos, string token, string msg, string hint)
        => new() { Ok = false, ErrorKind = kind, ErrorPos = pos, ErrorToken = token, ErrorMessage = msg, ErrorHint = hint };

    private static string BuildOptions(AxialAngleMode angle, IReadOnlyDictionary<string, double>? variables)
    {
        string mode = angle switch
        {
            AxialAngleMode.Deg => "deg",
            AxialAngleMode.Gon => "gon",
            _ => "rad"
        };
        if (variables is null || variables.Count == 0)
            return "{\"angle\":\"" + mode + "\"}";
        var sb = new System.Text.StringBuilder();
        sb.Append("{\"angle\":\"").Append(mode).Append("\",\"vars\":{");
        bool first = true;
        foreach (var kv in variables)
        {
            if (!first) sb.Append(',');
            first = false;
            sb.Append('"').Append(kv.Key).Append("\":").Append(kv.Value.ToString("R", System.Globalization.CultureInfo.InvariantCulture));
        }
        sb.Append("}}");
        return sb.ToString();
    }

    private static AxialResult Parse(string json)
    {
        try
        {
            using JsonDocument doc = JsonDocument.Parse(json);
            JsonElement root = doc.RootElement;
            bool ok = root.TryGetProperty("ok", out JsonElement okEl) && okEl.GetBoolean();
            if (!ok)
            {
                JsonElement e = root.TryGetProperty("error", out JsonElement err) ? err : default;
                return Fail(
                    e.TryGetProperty("kind", out JsonElement k) ? k.GetString() ?? "ReadableFailure" : "ReadableFailure",
                    e.TryGetProperty("pos", out JsonElement p) ? p.GetInt32() : -1,
                    e.TryGetProperty("token", out JsonElement t) ? t.GetString() ?? "" : "",
                    e.TryGetProperty("message", out JsonElement m) ? m.GetString() ?? "" : "",
                    e.TryGetProperty("hint", out JsonElement h) ? h.GetString() ?? "" : "");
            }
            return new AxialResult
            {
                Ok = true,
                Exact = root.TryGetProperty("exact", out JsonElement ex) && ex.GetBoolean(),
                Text = root.TryGetProperty("text", out JsonElement tx) ? tx.GetString() ?? "" : "",
                Approx = root.TryGetProperty("approx", out JsonElement ap) ? ap.GetDouble() : 0.0,
                Kind = root.TryGetProperty("kind", out JsonElement kd) ? kd.GetString() ?? "real" : "real",
                ParensFixed = root.TryGetProperty("parensFixed", out JsonElement pf) ? pf.GetInt32() : 0
            };
        }
        catch (JsonException)
        {
            return Fail("Internal", -1, "", "Kern-Antwort nicht lesbar: " + json, "");
        }
    }

    private static LinearSystemResult ParseLinear(string json)
    {
        try
        {
            using JsonDocument doc = JsonDocument.Parse(json);
            JsonElement root = doc.RootElement;
            bool ok = root.TryGetProperty("ok", out JsonElement okEl) && okEl.GetBoolean();

            var result = new LinearSystemResult
            {
                Ok = ok,
                Status = root.TryGetProperty("status", out JsonElement st) ? st.GetInt32() : 3,
                X = root.TryGetProperty("x", out JsonElement xx) ? xx.GetString() : "",
                Y = root.TryGetProperty("y", out JsonElement yy) ? yy.GetString() : "",
            };

            if (root.TryGetProperty("steps", out JsonElement stepsEl) && stepsEl.ValueKind == JsonValueKind.Array)
            {
                foreach (var step in stepsEl.EnumerateArray())
                {
                    result.Steps.Add(new SolutionStep
                    {
                        StepNumber = step.TryGetProperty("step", out JsonElement sn) ? sn.GetInt32() : 0,
                        Description = step.TryGetProperty("desc", out JsonElement sd) ? sd.GetString() ?? "" : "",
                        MathExpression = step.TryGetProperty("math", out JsonElement sm) ? sm.GetString() ?? "" : "",
                        Method = step.TryGetProperty("method", out JsonElement smt) ? smt.GetString() ?? "" : ""
                    });
                }
            }

            if (!ok && root.TryGetProperty("error", out JsonElement err))
            {
                result.ErrorKind = err.TryGetProperty("kind", out JsonElement k) ? k.GetString() : "Unknown";
                result.ErrorPos = err.TryGetProperty("pos", out JsonElement p) ? p.GetInt32() : -1;
                result.ErrorToken = err.TryGetProperty("token", out JsonElement t) ? t.GetString() : "";
                result.ErrorMessage = err.TryGetProperty("message", out JsonElement m) ? m.GetString() : "";
                result.ErrorHint = err.TryGetProperty("hint", out JsonElement h) ? h.GetString() : "";
            }

            return result;
        }
        catch (JsonException)
        {
            return LinearFail("Internal", -1, "", "Kern-Antwort nicht lesbar: " + json, "");
        }
    }
}
