using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Spark.Core;
using Spark.Engine;

namespace Spark.ProjectFormat;

/// <summary>
/// Turns a <see cref="Scene"/> into a <see cref="SceneFile"/> and back.
///
/// Serialisation is opt-in and explicit: a field is saved when it is public or carries
/// <c>[SerializeField]</c>. <c>[HideInInspector]</c> still saves — it only hides the field from the
/// inspector. Auto-property backing fields are never saved, which is why the JSON never fills up with
/// compiler noise.
/// </summary>
public sealed class SceneSerializer
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    private readonly ComponentRegistry _registry;

    public SceneSerializer(ComponentRegistry? registry = null) => _registry = registry ?? ComponentRegistry.Default;

    public List<string> Warnings { get; } = new();

    // ---------------------------------------------------------------- save

    public SceneFile ToFile(Scene scene)
    {
        ArgumentNullException.ThrowIfNull(scene);

        SceneFile file = new() { Format = SparkFile.CurrentFormat, Name = scene.Name };

        foreach (GameObject go in scene.Objects)
        {
            GameObjectFile goFile = new()
            {
                Id = go.Id.Value,
                Name = go.Name,
                Tag = go.Tag,
                Layer = go.Layer,
                Active = go.Active,
                Parent = go.Transform.Parent?.GameObject.Id.Value ?? 0,
                Transform = new TransformFile
                {
                    Position = new[] { go.Transform.Position.X, go.Transform.Position.Y, go.Transform.Position.Z },
                    Rotation = new[] { go.Transform.RotationEuler.X, go.Transform.RotationEuler.Y, go.Transform.RotationEuler.Z },
                    Scale = new[] { go.Transform.Scale.X, go.Transform.Scale.Y, go.Transform.Scale.Z }
                }
            };

            foreach (Component component in go.Components)
            {
                goFile.Components.Add(WriteComponent(component));
            }

            file.Objects.Add(goFile);
        }

        return file;
    }

    public void Save(Scene scene, string path)
    {
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        SceneFile file = ToFile(scene);
        string json = JsonSerializer.Serialize(file, JsonOptions);

        string? directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);

        File.WriteAllText(path, json);
        scene.Path = path;
        scene.IsDirty = false;
    }

    // ---------------------------------------------------------------- load

    public Scene Load(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if (!File.Exists(path)) throw new FileNotFoundException($"Scene not found: {path}", path);

        SceneFile file = JsonSerializer.Deserialize<SceneFile>(File.ReadAllText(path), JsonOptions)
            ?? throw new InvalidDataException($"Scene '{path}' deserialised to null.");

        Scene scene = FromFile(file);
        scene.Path = path;
        scene.IsDirty = false;
        return scene;
    }

    public Scene FromFile(SceneFile file)
    {
        ArgumentNullException.ThrowIfNull(file);
        Warnings.Clear();

        if (file.Format > SparkFile.CurrentFormat)
            Warnings.Add($"Scene was written by a newer Spark (format {file.Format}, this build reads {SparkFile.CurrentFormat}).");

        Scene scene = new(file.Name);
        Dictionary<int, GameObject> byId = new();

        foreach (GameObjectFile goFile in file.Objects)
        {
            SceneObjectId id = goFile.Id > 0 ? new SceneObjectId(goFile.Id) : scene.Ids.Next();
            GameObject go = new(id, goFile.Name)
            {
                Tag = goFile.Tag,
                Layer = goFile.Layer,
                Active = goFile.Active
            };

            go.Transform.Position = ReadVector3(goFile.Transform.Position, Spark.Core.Vector3.Zero);
            go.Transform.RotationEuler = ReadVector3(goFile.Transform.Rotation, Spark.Core.Vector3.Zero);
            go.Transform.Scale = ReadVector3(goFile.Transform.Scale, Spark.Core.Vector3.One);

            foreach (ComponentFile componentFile in goFile.Components)
            {
                if (!_registry.TryGetType(componentFile.Type, out Type? type) || type is null)
                {
                    Warnings.Add($"Unknown component type '{componentFile.Type}' on '{goFile.Name}'; skipped.");
                    continue;
                }

                Component component;
                try
                {
                    component = (Component)go.AddComponent(type);
                }
                catch (Exception ex)
                {
                    Warnings.Add($"Could not create '{componentFile.Type}' on '{goFile.Name}': {ex.Message}");
                    continue;
                }

                ReadComponent(component, componentFile.Properties);
            }

            scene.Add(go);
            byId[goFile.Id] = go;
        }

        // Second pass: the hierarchy. Done after every object exists so order in the file cannot matter.
        foreach (GameObjectFile goFile in file.Objects)
        {
            if (goFile.Parent == 0) continue;
            if (!byId.TryGetValue(goFile.Id, out GameObject? child)) continue;

            if (byId.TryGetValue(goFile.Parent, out GameObject? parent))
            {
                try
                {
                    child.Transform.SetParent(parent.Transform);
                }
                catch (InvalidOperationException ex)
                {
                    Warnings.Add($"Ignored invalid parent for '{goFile.Name}': {ex.Message}");
                }
            }
            else
            {
                Warnings.Add($"'{goFile.Name}' references missing parent id {goFile.Parent}; left as a root.");
            }
        }

        return scene;
    }

    // ---------------------------------------------------------------- reflection

    private ComponentFile WriteComponent(Component component)
    {
        ComponentFile file = new() { Type = _registry.NameOf(component) };

        foreach (FieldInfo field in SerializableFields(component.GetType()))
        {
            file.Properties[field.Name] = ToJson(field.GetValue(component));
        }

        WriteComponentExtras(component, file.Properties);
        return file;
    }

    private void ReadComponent(Component component, Dictionary<string, object?> properties)
    {
        Dictionary<string, JsonElement> elements = new(StringComparer.Ordinal);
        foreach ((string key, object? value) in properties)
        {
            if (value is JsonElement element) elements[key] = element;
        }

        foreach (FieldInfo field in SerializableFields(component.GetType()))
        {
            if (!elements.TryGetValue(field.Name, out JsonElement element)) continue;

            object? converted = FromJson(element, field.FieldType);
            if (converted is null) continue;

            try
            {
                field.SetValue(component, converted);
            }
            catch (Exception ex)
            {
                Warnings.Add($"Could not set '{component.GetType().Name}.{field.Name}': {ex.Message}");
            }
        }

        ReadComponentExtras(component, elements);
    }

    /// <summary>Asset references that are not plain fields. Full asset import lands in M4.</summary>
    private void WriteComponentExtras(Component component, Dictionary<string, object?> properties)
    {
        if (component is MeshRenderer renderer)
        {
            properties["mesh"] = renderer.Mesh?.Name ?? string.Empty;
            properties["albedo"] = (renderer.SharedMaterial?.Albedo ?? Color32.White).ToString();
        }
    }

    private void ReadComponentExtras(Component component, Dictionary<string, JsonElement> properties)
    {
        if (component is not MeshRenderer renderer) return;

        if (properties.TryGetValue("mesh", out JsonElement meshElement) && meshElement.ValueKind == JsonValueKind.String)
        {
            renderer.Mesh = (meshElement.GetString() ?? string.Empty) switch
            {
                "Cube" => Mesh.CreateCube(),
                "Quad" => Mesh.CreateQuad(),
                "" => null,
                _ => null
            };

            if (renderer.Mesh is null && (meshElement.GetString() ?? string.Empty).Length > 0)
                Warnings.Add($"Unknown built-in mesh '{meshElement.GetString()}'; asset loading arrives in M4.");
        }

        if (properties.TryGetValue("albedo", out JsonElement albedoElement) && albedoElement.ValueKind == JsonValueKind.String)
        {
            renderer.SharedMaterial = new Material
            {
                Name = "Instance",
                Handle = 1,
                Albedo = Color32.FromHex(albedoElement.GetString() ?? "#FFFFFFFF")
            };
        }
    }

    private static IEnumerable<FieldInfo> SerializableFields(Type type)
    {
        for (Type? current = type; current is not null && current != typeof(object); current = current.BaseType)
        {
            FieldInfo[] fields = current.GetFields(
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);

            foreach (FieldInfo field in fields)
            {
                if (field.IsStatic || field.IsInitOnly || field.IsLiteral) continue;
                if (field.IsNotSerialized) continue;
                if (field.GetCustomAttribute<CompilerGeneratedAttribute>() is not null) continue;
                if (!field.IsPublic && field.GetCustomAttribute<SerializeFieldAttribute>() is null) continue;

                yield return field;
            }
        }
    }

    private static object? ToJson(object? value) => value switch
    {
        null => null,
        bool or string or int or float or double or long or byte => value,
        Color32 colour => colour.ToString(),
        Vector3 vector => new[] { vector.X, vector.Y, vector.Z },
        Enum enumeration => enumeration.ToString(),
        _ => value.ToString()
    };

    private static object? FromJson(JsonElement element, Type fieldType)
    {
        if (element.ValueKind == JsonValueKind.Null) return null;

        if (fieldType == typeof(float)) return GetFloat(element);
        if (fieldType == typeof(double)) return GetFloat(element);
        if (fieldType == typeof(int)) return element.ValueKind == JsonValueKind.Number ? element.GetInt32() : 0;
        if (fieldType == typeof(long)) return element.ValueKind == JsonValueKind.Number ? element.GetInt64() : 0L;
        if (fieldType == typeof(byte)) return element.ValueKind == JsonValueKind.Number ? element.GetByte() : (byte)0;
        if (fieldType == typeof(bool))
        {
            return element.ValueKind is JsonValueKind.True or JsonValueKind.False ? element.GetBoolean() : (bool?)null;
        }
        if (fieldType == typeof(string)) return element.ValueKind == JsonValueKind.String ? element.GetString() : element.ToString();
        if (fieldType == typeof(Color32)) return Color32.FromHex(element.ValueKind == JsonValueKind.String ? element.GetString() ?? string.Empty : string.Empty);
        if (fieldType == typeof(Vector3)) return ReadVector3FromElement(element);
        if (fieldType.IsEnum)
        {
            string? text = element.ValueKind == JsonValueKind.String ? element.GetString() : element.ToString();
            return string.IsNullOrEmpty(text) ? null : Enum.Parse(fieldType, text, ignoreCase: true);
        }

        return null;
    }

    private static float GetFloat(JsonElement element) => element.ValueKind switch
    {
        JsonValueKind.Number => element.GetSingle(),
        JsonValueKind.String => float.TryParse(element.GetString(), System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out float parsed) ? parsed : 0f,
        _ => 0f
    };

    private static Vector3 ReadVector3FromElement(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Array || element.GetArrayLength() < 3) return Spark.Core.Vector3.Zero;

        int i = 0;
        float[] values = new float[3];
        foreach (JsonElement item in element.EnumerateArray())
        {
            values[i++] = GetFloat(item);
            if (i == 3) break;
        }
        return new Vector3(values[0], values[1], values[2]);
    }

    private static Vector3 ReadVector3(float[]? values, Vector3 fallback) =>
        values is { Length: >= 3 } ? new Vector3(values[0], values[1], values[2]) : fallback;
}
