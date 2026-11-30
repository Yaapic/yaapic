namespace Yaapic.Core.Grpc.Proto;

/// <summary>
/// The <c>google/protobuf/*.proto</c> well-known types, embedded so imports resolve without files.
/// Copied from the protobuf repository (BSD-3-Clause, Copyright 2008 Google Inc.), comments trimmed.
/// </summary>
public static class WellKnownProtos
{
    private const string License = """
        // Protocol Buffers - Google's data interchange format
        // Copyright 2008 Google Inc.  All rights reserved.
        // Use of this source code is governed by a BSD-style license:
        // https://developers.google.com/open-source/licenses/bsd

        """;

    private static readonly Dictionary<string, string> Files = new(StringComparer.Ordinal)
    {
        ["google/protobuf/any.proto"] = License + """
            syntax = "proto3";
            package google.protobuf;
            option go_package = "google.golang.org/protobuf/types/known/anypb";
            option java_package = "com.google.protobuf";
            option java_outer_classname = "AnyProto";
            option java_multiple_files = true;
            option csharp_namespace = "Google.Protobuf.WellKnownTypes";

            message Any {
              string type_url = 1;
              bytes value = 2;
            }
            """,
        ["google/protobuf/duration.proto"] = License + """
            syntax = "proto3";
            package google.protobuf;
            option java_package = "com.google.protobuf";
            option java_outer_classname = "DurationProto";
            option java_multiple_files = true;
            option csharp_namespace = "Google.Protobuf.WellKnownTypes";

            message Duration {
              int64 seconds = 1;
              int32 nanos = 2;
            }
            """,
        ["google/protobuf/empty.proto"] = License + """
            syntax = "proto3";
            package google.protobuf;
            option java_package = "com.google.protobuf";
            option java_outer_classname = "EmptyProto";
            option java_multiple_files = true;
            option csharp_namespace = "Google.Protobuf.WellKnownTypes";

            message Empty {}
            """,
        ["google/protobuf/field_mask.proto"] = License + """
            syntax = "proto3";
            package google.protobuf;
            option java_package = "com.google.protobuf";
            option java_outer_classname = "FieldMaskProto";
            option java_multiple_files = true;
            option csharp_namespace = "Google.Protobuf.WellKnownTypes";

            message FieldMask {
              repeated string paths = 1;
            }
            """,
        ["google/protobuf/struct.proto"] = License + """
            syntax = "proto3";
            package google.protobuf;
            option java_package = "com.google.protobuf";
            option java_outer_classname = "StructProto";
            option java_multiple_files = true;
            option csharp_namespace = "Google.Protobuf.WellKnownTypes";

            message Struct {
              map<string, Value> fields = 1;
            }

            message Value {
              oneof kind {
                NullValue null_value = 1;
                double number_value = 2;
                string string_value = 3;
                bool bool_value = 4;
                Struct struct_value = 5;
                ListValue list_value = 6;
              }
            }

            enum NullValue {
              NULL_VALUE = 0;
            }

            message ListValue {
              repeated Value values = 1;
            }
            """,
        ["google/protobuf/timestamp.proto"] = License + """
            syntax = "proto3";
            package google.protobuf;
            option java_package = "com.google.protobuf";
            option java_outer_classname = "TimestampProto";
            option java_multiple_files = true;
            option csharp_namespace = "Google.Protobuf.WellKnownTypes";

            message Timestamp {
              int64 seconds = 1;
              int32 nanos = 2;
            }
            """,
        ["google/protobuf/wrappers.proto"] = License + """
            syntax = "proto3";
            package google.protobuf;
            option java_package = "com.google.protobuf";
            option java_outer_classname = "WrappersProto";
            option java_multiple_files = true;
            option csharp_namespace = "Google.Protobuf.WellKnownTypes";

            message DoubleValue { double value = 1; }
            message FloatValue { float value = 1; }
            message Int64Value { int64 value = 1; }
            message UInt64Value { uint64 value = 1; }
            message Int32Value { int32 value = 1; }
            message UInt32Value { uint32 value = 1; }
            message BoolValue { bool value = 1; }
            message StringValue { string value = 1; }
            message BytesValue { bytes value = 1; }
            """,
    };

    /// <summary>The import paths of the embedded files.</summary>
    public static IReadOnlyCollection<string> Paths => Files.Keys;

    /// <summary>Looks up an embedded file.</summary>
    /// <param name="importPath">The import path, such as <c>google/protobuf/any.proto</c>.</param>
    /// <param name="text">The file text when found.</param>
    /// <returns>True when the path is a well-known file.</returns>
    public static bool TryGet(string importPath, out string text) => Files.TryGetValue(importPath, out text!);
}
