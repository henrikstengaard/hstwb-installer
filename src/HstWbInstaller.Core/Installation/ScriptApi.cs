using HstWbInstaller.Core.DataSets;
using Jint;
using Jint.Native;
using Jint.Native.Object;
using Jint.Runtime;
using Jint.Runtime.Interop;

namespace HstWbInstaller.Core.Installation;

/// <summary>
/// The functions and values that install scripts can use. They are described in install-scripts/hstwb-installer.d.ts.
/// </summary>
/// <param name="volumes">Mounted partitions and files of the script.</param>
/// <param name="deviceNames">Device names of the partitions. The one the Amiga boots from is the first.</param>
/// <param name="dataSet">Files to install.</param>
/// <param name="options">Id of the selected choice for each option.</param>
/// <param name="log">Receives what the script writes to the log.</param>
/// <param name="cancellationToken">Cancels the functions.</param>
internal sealed class ScriptApi(AmigaVolumes volumes, IReadOnlyList<string> deviceNames, DataSetMatch dataSet,
    IReadOnlyDictionary<string, string> options, IProgress<string>? log, CancellationToken cancellationToken)
{
    public void AddTo(Engine engine)
    {
        engine.SetValue("options", CreateOptions(engine));
        engine.SetValue("volumes",
            new JsArray(engine, deviceNames.Select(name => (JsValue)new JsString(name)).ToArray()));

        Add("adf", args => MountAdf(GetString(args, 0, "id")));
        Add("exists", args => Wait(volumes.ExistsAsync(GetString(args, 0, "path"))) ? JsBoolean.True : JsBoolean.False);
        Add("readText", args => new JsString(Wait(volumes.ReadTextAsync(GetString(args, 0, "path")))));

        AddAction("copy", args => volumes.CopyAsync(GetString(args, 0, "from"), GetString(args, 1, "to"),
            GetAll(args, 2), cancellationToken));
        AddAction("makeDir", args => volumes.MakeDirectoryAsync(GetString(args, 0, "path")));
        AddAction("remove", args => volumes.RemoveAsync(GetString(args, 0, "path"), GetAll(args, 1), cancellationToken));
        AddAction("rename", args => volumes.RenameAsync(GetString(args, 0, "from"), GetString(args, 1, "to")));
        AddAction("protect", args => volumes.ProtectAsync(GetString(args, 0, "path"), GetString(args, 1, "bits")));
        AddAction("writeText", args => volumes.WriteTextAsync(GetString(args, 0, "path"), GetString(args, 1, "text")));
        AddAction("extract", args => volumes.ExtractAsync(GetString(args, 0, "archive"), GetString(args, 1, "to"),
            cancellationToken));
        AddAction("iconPos", args => volumes.SetIconPositionAsync(GetString(args, 0, "path"), GetIconPosition(args)));
        AddAction("log", args =>
        {
            log?.Report(GetString(args, 0, "text"));
            return Task.CompletedTask;
        });
        AddAction("fail", args => throw new IOException(GetString(args, 0, "text")));
        return;

        void Add(string name, Func<JsValue[], JsValue> function) =>
            engine.SetValue(name, new ClrFunction(engine, name, (_, args) => Call(() => function(args.ToArray()))));

        void AddAction(string name, Func<JsValue[], Task> action) => Add(name, args =>
        {
            Wait(action(args));
            return JsValue.Undefined;
        });
    }

    private JsObject CreateOptions(Engine engine)
    {
        var result = new JsObject(engine);
        foreach (var (id, choice) in options)
        {
            result.Set(id, choice);
        }

        return result;
    }

    private JsValue MountAdf(string id)
    {
        var match = dataSet.Files.FirstOrDefault(file => file.File.Id.Equals(id, StringComparison.OrdinalIgnoreCase)) ??
                    throw new IOException($"The data set '{dataSet.DataSet.Id}' has no file with the id '{id}'.");
        if (match.ScannedFile is not { } file)
        {
            return JsValue.Null;
        }

        if (volumes.IsMounted(id))
        {
            return new JsString(id);
        }

        if (file.ImagePath is null)
        {
            Wait(volumes.MountAdfAsync(id, file.Path));
            return new JsString(id);
        }

        using var image = new IsoImage(file.ImagePath);
        using var stream = image.OpenFile(file.Path);
        Wait(volumes.MountAdfAsync(id, stream, cancellationToken));
        return new JsString(id);
    }

    private JsValue Call(Func<JsValue> function)
    {
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            return function();
        }
        catch (Exception e) when (e is not (IOException or OperationCanceledException or JintException))
        {
            // damaged disks can make the file systems throw any exception. The script engine adds where it's called
            throw new IOException(e.Message, e);
        }
    }

    // scripts are run on their own thread, so it can be blocked
    private static void Wait(Task task) => task.GetAwaiter().GetResult();

    private static T Wait<T>(Task<T> task) => task.GetAwaiter().GetResult();

    private static string GetString(JsValue[] args, int index, string name) =>
        index < args.Length && args[index].IsString()
            ? args[index].AsString()
            : throw new IOException($"'{name}' must be a text.");

    private static bool GetAll(JsValue[] args, int index)
    {
        var all = GetProperties(args, index, "all").GetValueOrDefault("all");
        return all is null || all.IsUndefined()
            ? false
            : all.IsBoolean()
                ? all.AsBoolean()
                : throw new IOException("'all' must be true or false.");
    }

    private static IconPosition GetIconPosition(JsValue[] args)
    {
        var window = GetProperties(args, 3, "drawerX", "drawerY", "drawerWidth", "drawerHeight");
        return new IconPosition(
            GetNumber(args.ElementAtOrDefault(1), "x"), GetNumber(args.ElementAtOrDefault(2), "y"),
            GetWindowNumber("drawerX"), GetWindowNumber("drawerY"),
            GetWindowNumber("drawerWidth"), GetWindowNumber("drawerHeight"));

        short? GetWindowNumber(string name) => (short?)GetNumber(window.GetValueOrDefault(name), name);
    }

    private static int? GetNumber(JsValue? value, string name)
    {
        if (value is null || value.IsNull() || value.IsUndefined())
        {
            return null;
        }

        return value.IsNumber() && double.IsInteger(value.AsNumber()) &&
               value.AsNumber() is >= short.MinValue and <= short.MaxValue
            ? (int)value.AsNumber()
            : throw new IOException($"'{name}' must be a whole number from {short.MinValue} to {short.MaxValue}.");
    }

    /// <summary>
    /// Get the properties of an object with optional settings. A property that isn't known is an error, as it's a typing mistake.
    /// </summary>
    private static Dictionary<string, JsValue> GetProperties(JsValue[] args, int index, params string[] names)
    {
        if (index >= args.Length || args[index].IsUndefined())
        {
            return [];
        }

        if (args[index] is not ObjectInstance instance)
        {
            throw new IOException($"The settings must be an object, for example {{ {names[0]}: ... }}.");
        }

        var properties = instance.GetOwnPropertyKeys(Types.String)
            .ToDictionary(key => key.AsString(), key => instance.Get(key));
        return properties.Keys.FirstOrDefault(key => !names.Contains(key)) is { } unknown
            ? throw new IOException($"The setting '{unknown}' isn't known. It can be {string.Join(", ", names)}.")
            : properties;
    }
}
