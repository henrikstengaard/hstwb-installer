using Acornima;
using Jint;
using Jint.Runtime;
using Jint.Runtime.Modules;

namespace HstWbInstaller.Core.Installation;

/// <summary>
/// Runs install scripts, which are JavaScript modules. They can only use the functions they are given,
/// and import other scripts from their own directory and the shared directory.
/// </summary>
internal static class ScriptRunner
{
    private const int MaxRecursion = 500;

    /// <summary>
    /// Run a script and wait until it's done.
    /// </summary>
    /// <param name="directory">Directory with the script.</param>
    /// <param name="sharedDirectory">Directory with the scripts that are imported with "hstwb/".</param>
    /// <param name="addApi">Adds the functions the script can use.</param>
    /// <param name="cancellationToken">Stops the script.</param>
    /// <exception cref="IOException">The script has an error or fails. The message tells where.</exception>
    /// <exception cref="OperationCanceledException">The script is cancelled.</exception>
    public static void Run(string directory, string sharedDirectory, Action<Engine> addApi,
        CancellationToken cancellationToken)
    {
        using var engine = new Engine(options =>
        {
            options.Strict();
            options.DisableStringCompilation();
            options.LimitRecursion(MaxRecursion);
            options.RegexTimeoutInterval(TimeSpan.FromSeconds(10));
            options.CancellationToken(cancellationToken);
            options.EnableModules(new ScriptModuleLoader(directory, sharedDirectory));

            // scripts see errors from the functions as normal errors with a message
            options.CatchClrExceptions(e => e is IOException);
        });
        addApi(engine);

        try
        {
            engine.Modules.Import(ScriptModuleLoader.EntryPoint);
        }
        catch (Exception e) when (cancellationToken.IsCancellationRequested)
        {
            throw new OperationCanceledException("The script is cancelled.", e, cancellationToken);
        }
        catch (JavaScriptException e)
        {
            throw CreateException(e.Message, e.Location.SourceFile, e.Location.Start.Line, e);
        }
        catch (ParseErrorException e)
        {
            throw CreateException(e.Description, e.SourceFile, e.LineNumber, e);
        }
        catch (JintException e)
        {
            throw new IOException($"The script failed: {e.Message}", e);
        }
    }

    private static IOException CreateException(string message, string? file, int line, Exception e) =>
        new(file is null ? message : $"{message} ({ScriptModuleLoader.GetDisplayName(file)}, line {line})", e);

    /// <summary>
    /// Loads scripts with a key instead of a path: "script/" is the directory of the script and "hstwb/" the shared one.
    /// </summary>
    private sealed class ScriptModuleLoader(string directory, string sharedDirectory) : IModuleLoader
    {
        private const string ScriptPrefix = "script/";
        private const string SharedPrefix = "hstwb/";

        public const string EntryPoint = ScriptPrefix + InstallScriptLoader.ScriptFilename;

        public static string GetDisplayName(string key) =>
            key.StartsWith(ScriptPrefix, StringComparison.Ordinal) ? key[ScriptPrefix.Length..] : key;

        public ResolvedSpecifier Resolve(string? referencingModuleLocation, ModuleRequest moduleRequest)
        {
            var specifier = moduleRequest.Specifier;
            var key = referencingModuleLocation is null || specifier.StartsWith(SharedPrefix, StringComparison.Ordinal)
                ? Combine([], specifier)
                : specifier.StartsWith("./", StringComparison.Ordinal) ||
                  specifier.StartsWith("../", StringComparison.Ordinal)
                    ? Combine(referencingModuleLocation.Split('/')[..^1], specifier)
                    : null;

            if (key is null || !key.EndsWith(".js", StringComparison.Ordinal) ||
                (!key.StartsWith(ScriptPrefix, StringComparison.Ordinal) &&
                 !key.StartsWith(SharedPrefix, StringComparison.Ordinal)))
            {
                throw new IOException(
                    $"'{specifier}' can't be imported. Use './' for scripts in the same directory and 'hstwb/' for the shared ones.");
            }

            return new ResolvedSpecifier(moduleRequest, key, null, SpecifierType.Bare);
        }

        public Module LoadModule(Engine engine, ResolvedSpecifier resolved)
        {
            var isShared = resolved.Key.StartsWith(SharedPrefix, StringComparison.Ordinal);
            var path = Path.Combine(
                [isShared ? sharedDirectory : directory, .. resolved.Key.Split('/').Skip(1)]);

            string code;
            try
            {
                code = File.ReadAllText(path);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                throw new IOException($"Failed to read the script '{GetDisplayName(resolved.Key)}': {e.Message}", e);
            }

            return ModuleFactory.BuildSourceTextModule(engine, resolved, code);
        }

        /// <summary>
        /// Combine names with a relative path. Returns null, if it leads out of the directory or isn't valid.
        /// </summary>
        private static string? Combine(IEnumerable<string> directoryNames, string relativePath)
        {
            var names = directoryNames.ToList();
            foreach (var name in relativePath.Split('/'))
            {
                switch (name)
                {
                    case ".":
                        break;

                    // the first name is the prefix
                    case ".." when names.Count > 1:
                        names.RemoveAt(names.Count - 1);
                        break;
                    case "" or "..":
                        return null;
                    default:
                        if (name.IndexOfAny(['\\', ':', '\0']) >= 0)
                        {
                            return null;
                        }

                        names.Add(name);
                        break;
                }
            }

            return string.Join('/', names);
        }
    }
}
