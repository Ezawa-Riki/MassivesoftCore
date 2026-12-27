using System.Globalization;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;

namespace MassivesoftCore.Editing;

internal static class PropertyEdits
{
    public static void Patch(object target, JsonObject? edits, JsonSerializerOptions options, List<Member>? written = null)
    {
        if (edits == null) return;
        foreach (var (path, node) in edits)
        {
            foreach (var member in PropertyPath.Resolve(target, path))
            {
                if (member.Owner is Slot && member.Property.Name is "Id" or "Parent" or "Name")
                    throw new FormatException($"Use modifySlots for slot identities: {path}");
                if (!member.Property.CanWrite) throw new FormatException($"Read-only property: {path}");
                if (node is JsonObject nested && member.Value is { } existing &&
                    existing.GetType().IsClass && existing is not System.Collections.IEnumerable)
                {
                    Patch(existing, nested, options, written);
                    continue;
                }
                if (node == null && new NullabilityInfoContext().Create(member.Property).WriteState == NullabilityState.NotNull)
                    throw new FormatException($"Cannot set {path} to null.");
                if (written?.Any(member.SameTarget) == true)
                    throw new FormatException($"Overlapping slot edits: {path}");
                written?.Add(member);
                member.Set(node?.Deserialize(member.Type, options));
            }
        }
    }

    private static Type NumberType(Member member)
    {
        var type = Nullable.GetUnderlyingType(member.Type) ?? member.Type;
        if (type.IsEnum || Type.GetTypeCode(type) is < TypeCode.SByte or > TypeCode.Decimal)
            throw new FormatException($"{member.Property.Name} is not numeric.");
        return type;
    }

    private static double ReadNumber(Member member)
    {
        NumberType(member);
        return Convert.ToDouble(member.Value ?? throw new FormatException($"{member.Property.Name} is null."),
            CultureInfo.InvariantCulture);
    }

    private static object ConvertNumber(double result, Type type)
    {
        if (type == typeof(float) && !float.IsFinite((float)result))
            throw new OverflowException("Single-precision overflow.");
        if (Type.GetTypeCode(type) <= TypeCode.UInt64 && Math.Truncate(result) != result)
            throw new ArithmeticException($"Use round, floor or ceil to assign {result} to {type.Name}.");
        return Convert.ChangeType(result, type, CultureInfo.InvariantCulture);
    }

    public static void Calculate(EditContext context, Dictionary<string, string>? edits)
    {
        if (edits == null) return;
        // Defer all writes so a formula cannot see another formula's output.
        List<(Member Member, object Result)> pending = [];
        foreach (var (path, expression) in edits)
        {
            try
            {
                foreach (var target in PropertyPath.Resolve(context.Draft, path))
                {
                    double Read(string token)
                    {
                        if (token == "$value") return ReadNumber(target);
                        var matches = context.Read(token);
                        if (matches.Count != 1) throw new FormatException($"Expected one value from {token}.");
                        return ReadNumber(matches[0]);
                    }

                    if (pending.Any(p => p.Member.SameTarget(target)))
                        throw new FormatException("Overlapping numeric edits.");
                    var result = new Formula(expression, Read).Evaluate();
                    pending.Add((target, ConvertNumber(result, NumberType(target))));
                }
            }
            catch (Exception ex) when (ex is FormatException or ArithmeticException or ArgumentException)
            {
                throw new FormatException($"{path} = {expression}: {ex.Message}", ex);
            }
        }
        foreach (var (member, value) in pending) member.Set(value);
    }
}
