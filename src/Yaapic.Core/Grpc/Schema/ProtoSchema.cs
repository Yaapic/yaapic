using System.Text;
using Yaapic.Localization;

namespace Yaapic.Core.Grpc.Schema;

/// <summary>A resolved, immutable (once built) protobuf schema.</summary>
public sealed class ProtoSchema
{
    private readonly Dictionary<string, ProtoMessage> _messages = new(StringComparer.Ordinal);
    private readonly Dictionary<string, ProtoEnum> _enums = new(StringComparer.Ordinal);
    private readonly Dictionary<string, ProtoMethod> _methods = new(StringComparer.Ordinal);

    private ProtoSchema()
    {
    }

    /// <summary>All services.</summary>
    public IReadOnlyList<ProtoService> Services { get; private set; } = [];

    /// <summary>Finds a message by full name.</summary>
    /// <param name="fullName">Fully qualified name.</param>
    /// <returns>The message, or null.</returns>
    public ProtoMessage? FindMessage(string fullName) => _messages.GetValueOrDefault(fullName);

    /// <summary>Finds an enum by full name.</summary>
    /// <param name="fullName">Fully qualified name.</param>
    /// <returns>The enum, or null.</returns>
    public ProtoEnum? FindEnum(string fullName) => _enums.GetValueOrDefault(fullName);

    /// <summary>Finds a method by <c>pkg.Service/Method</c>.</summary>
    /// <param name="fullName">Service full name, slash, method name.</param>
    /// <returns>The method, or null.</returns>
    public ProtoMethod? FindMethod(string fullName) => _methods.GetValueOrDefault(fullName);

    /// <summary>Registers and resolves every type of the given files.</summary>
    /// <param name="files">Unresolved files.</param>
    /// <returns>The schema, or null with the errors when resolution failed.</returns>
    public static (ProtoSchema? Schema, IReadOnlyList<string> Errors) Build(IReadOnlyList<ProtoFileDef> files)
    {
        var schema = new ProtoSchema();
        var errors = new List<string>();
        var symbols = new HashSet<string>(StringComparer.Ordinal); // types and namespaces, for first-component lookup
        var pending = new List<(ProtoMessageDef Def, ProtoMessage Msg, ProtoFileDef File)>();

        foreach (var file in files)
        {
            var parts = file.Package.Length == 0 ? [] : file.Package.Split('.');
            for (var i = 1; i <= parts.Length; i++)
                symbols.Add(string.Join('.', parts.Take(i)));
            foreach (var m in file.Messages)
                Register(m, file.Package, file, schema, symbols, errors, pending);
            foreach (var e in file.Enums)
                RegisterEnum(e, file.Package, schema, symbols, errors);
        }

        foreach (var (def, msg, file) in pending)
            Link(def, msg, file, schema, symbols, errors);

        var services = new List<ProtoService>();
        foreach (var file in files)
        {
            foreach (var s in file.Services)
                services.Add(BuildService(s, file, schema, symbols, errors));
        }

        schema.Services = services;
        return errors.Count == 0 ? (schema, errors) : (null, errors);
    }

    private static ProtoService BuildService(ProtoServiceDef s, ProtoFileDef file, ProtoSchema schema,
        HashSet<string> symbols, List<string> errors)
    {
        var sName = Join(file.Package, s.Name);
        var methods = new List<ProtoMethod>();
        foreach (var m in s.Methods)
        {
            var input = ResolveName(m.InputType, file.Package, schema, symbols) as ProtoMessage;
            var output = ResolveName(m.OutputType, file.Package, schema, symbols) as ProtoMessage;
            if (input is null)
                errors.Add(Strings.ProtoUnknownType(m.InputType, $"{sName}/{m.Name}"));
            if (output is null)
                errors.Add(Strings.ProtoUnknownType(m.OutputType, $"{sName}/{m.Name}"));
            if (input is null || output is null)
                continue;

            var method = new ProtoMethod(m.Name, $"{sName}/{m.Name}", input, output, m.ClientStreaming, m.ServerStreaming);
            methods.Add(method);
            schema._methods[method.FullName] = method;
        }

        return new ProtoService(sName, methods);
    }

    private static string Join(string scope, string name) => scope.Length == 0 ? name : scope + "." + name;

    private bool Has(string full) => _messages.ContainsKey(full) || _enums.ContainsKey(full);

    private static void Register(ProtoMessageDef def, string scope, ProtoFileDef file, ProtoSchema schema,
        HashSet<string> symbols, List<string> errors, List<(ProtoMessageDef, ProtoMessage, ProtoFileDef)> pending)
    {
        var full = Join(scope, def.Name);
        if (schema.Has(full))
        {
            errors.Add(Strings.ProtoDuplicateType(full));
            return;
        }

        symbols.Add(full);
        var msg = new ProtoMessage(full, def.IsMapEntry);
        schema._messages[full] = msg;
        pending.Add((def, msg, file));
        foreach (var n in def.Nested)
            Register(n, full, file, schema, symbols, errors, pending);
        foreach (var e in def.Enums)
            RegisterEnum(e, full, schema, symbols, errors);
    }

    private static void RegisterEnum(ProtoEnumDef def, string scope, ProtoSchema schema, HashSet<string> symbols,
        List<string> errors)
    {
        var full = Join(scope, def.Name);
        if (schema.Has(full))
        {
            errors.Add(Strings.ProtoDuplicateType(full));
            return;
        }

        symbols.Add(full);
        schema._enums[full] = new ProtoEnum(full, def.Values);
    }

    private static object? ResolveName(string name, string scope, ProtoSchema schema, HashSet<string> symbols)
    {
        object? Lookup(string full) =>
            schema._messages.TryGetValue(full, out var m) ? m : schema._enums.TryGetValue(full, out var e) ? e : null;

        if (name.StartsWith('.'))
            return Lookup(name[1..]);

        var dot = name.IndexOf('.');
        var first = dot < 0 ? name : name[..dot];
        while (true)
        {
            // The first component decides the scope; the remainder must then match inside it.
            if (symbols.Contains(Join(scope, first)))
                return Lookup(Join(scope, name));
            if (scope.Length == 0)
                return null;
            var cut = scope.LastIndexOf('.');
            scope = cut < 0 ? "" : scope[..cut];
        }
    }

    private static void Link(ProtoMessageDef def, ProtoMessage msg, ProtoFileDef file, ProtoSchema schema,
        HashSet<string> symbols, List<string> errors)
    {
        var proto3 = file.Syntax == "proto3";
        var fields = new List<ProtoField>();
        foreach (var f in def.Fields)
        {
            var type = f.Type;
            ProtoMessage? mt = null;
            ProtoEnum? et = null;
            if (f.TypeName is not null && (type is null or ProtoFieldType.Message or ProtoFieldType.Enum or ProtoFieldType.Group))
            {
                switch (ResolveName(f.TypeName, msg.FullName, schema, symbols))
                {
                    case ProtoMessage m:
                        mt = m;
                        if (type != ProtoFieldType.Group)
                            type = ProtoFieldType.Message;
                        break;
                    case ProtoEnum e:
                        et = e;
                        type = ProtoFieldType.Enum;
                        break;
                    default:
                        errors.Add(Strings.ProtoUnknownType(f.TypeName, msg.FullName));
                        continue;
                }
            }

            if (type is not { } t)
            {
                errors.Add(Strings.ProtoUnknownType(f.TypeName, msg.FullName));
                continue;
            }

            var packed = f.Packed ?? (proto3 && f.Repeated &&
                t is not (ProtoFieldType.String or ProtoFieldType.Bytes or ProtoFieldType.Message or ProtoFieldType.Group));
            var oneof = f.OneofIndex is { } i && i >= 0 && i < def.Oneofs.Count ? def.Oneofs[i] : null;
            fields.Add(new ProtoField(f.Name, f.JsonName ?? CamelCase(f.Name), f.Number, t, f.Repeated, packed,
                f.OneofIndex, oneof)
            { MessageType = mt, EnumType = et, HasPresence = !proto3 || f.Proto3Optional || f.OneofIndex is not null });
        }

        msg.Fields = fields;
    }

    private static string CamelCase(string name)
    {
        var sb = new StringBuilder(name.Length);
        var up = false;
        foreach (var c in name)
        {
            if (c == '_')
                up = true;
            else
            {
                sb.Append(up ? char.ToUpperInvariant(c) : c);
                up = false;
            }
        }

        return sb.ToString();
    }
}
