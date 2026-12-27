using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;

namespace WeepForTheDeparted.Tests;

internal static partial class VisualDagTests
{
    private static Dictionary<string, TypeEdgeSet> BuildCompiledDependencyGraph(string assemblyPath)
    {
        using var stream = File.OpenRead(assemblyPath);
        using var peReader = new PEReader(stream);
        MetadataReader reader = peReader.GetMetadataReader();
        OpcodeTable opcodes = OpcodeTable.Shared;
        var graph = new Dictionary<string, TypeEdgeSet>(StringComparer.Ordinal);

        foreach (TypeDefinitionHandle typeHandle in reader.TypeDefinitions)
        {
            TypeDefinition typeDef = reader.GetTypeDefinition(typeHandle);
            TypeDefinitionHandle outerHandle = GetOuterTypeHandle(reader, typeHandle);
            TypeDefinition outerDef = reader.GetTypeDefinition(outerHandle);
            string outerNs = reader.GetString(outerDef.Namespace);
            string outerFullName = GetTypeDefFullName(reader, outerHandle);

            if (!graph.TryGetValue(outerFullName, out TypeEdgeSet? edges))
            {
                edges = new TypeEdgeSet(outerNs);
                graph[outerFullName] = edges;
            }

            var collector = new ReferenceCollector(reader, outerFullName, edges.Targets);
            InspectTypeDefinition(peReader, reader, opcodes, typeDef, collector);
        }

        return graph;
    }

    private static void InspectTypeDefinition(
        PEReader peReader,
        MetadataReader reader,
        OpcodeTable opcodes,
        TypeDefinition typeDef,
        ReferenceCollector collector
    )
    {
        if (!typeDef.BaseType.IsNil)
            collector.AddEntity(typeDef.BaseType);

        foreach (InterfaceImplementationHandle ifaceHandle in typeDef.GetInterfaceImplementations())
            collector.AddEntity(reader.GetInterfaceImplementation(ifaceHandle).Interface);

        InspectGenericParameters(reader, typeDef.GetGenericParameters(), collector);

        foreach (FieldDefinitionHandle fieldHandle in typeDef.GetFields())
            reader.GetFieldDefinition(fieldHandle).DecodeSignature(collector, genericContext: null);

        foreach (PropertyDefinitionHandle propHandle in typeDef.GetProperties())
            reader
                .GetPropertyDefinition(propHandle)
                .DecodeSignature(collector, genericContext: null);

        foreach (EventDefinitionHandle eventHandle in typeDef.GetEvents())
            collector.AddEntity(reader.GetEventDefinition(eventHandle).Type);

        foreach (MethodDefinitionHandle methodHandle in typeDef.GetMethods())
        {
            MethodDefinition methodDef = reader.GetMethodDefinition(methodHandle);
            methodDef.DecodeSignature(collector, genericContext: null);
            InspectGenericParameters(reader, methodDef.GetGenericParameters(), collector);
            if (methodDef.RelativeVirtualAddress != 0)
                InspectMethodBody(peReader, opcodes, methodDef, collector);
        }
    }

    private static void InspectGenericParameters(
        MetadataReader reader,
        GenericParameterHandleCollection parameters,
        ReferenceCollector collector
    )
    {
        foreach (GenericParameterHandle paramHandle in parameters)
        {
            GenericParameter param = reader.GetGenericParameter(paramHandle);
            foreach (GenericParameterConstraintHandle constraintHandle in param.GetConstraints())
                collector.AddEntity(reader.GetGenericParameterConstraint(constraintHandle).Type);
        }
    }

    private static void InspectMethodBody(
        PEReader peReader,
        OpcodeTable opcodes,
        MethodDefinition methodDef,
        ReferenceCollector collector
    )
    {
        MethodBodyBlock body = peReader.GetMethodBody(methodDef.RelativeVirtualAddress);
        if (!body.LocalSignature.IsNil)
            collector.AddStandaloneSignature(body.LocalSignature);

        foreach (
            EntityHandle catchType in body
                .ExceptionRegions.Select(static region => region.CatchType)
                .Where(static handle => !handle.IsNil)
        )
            collector.AddEntity(catchType);

        BlobReader il = body.GetILReader();
        while (il.RemainingBytes > 0)
        {
            OperandType operandType = opcodes.ReadNextOperandType(ref il);
            if (IsMetadataTokenOperand(operandType))
                collector.AddEntity(MetadataTokens.EntityHandle(il.ReadInt32()));
            else
                OpcodeTable.SkipOperand(ref il, operandType);
        }
    }

    private static bool IsMetadataTokenOperand(OperandType operandType) =>
        operandType
            is OperandType.InlineField
                or OperandType.InlineMethod
                or OperandType.InlineSig
                or OperandType.InlineTok
                or OperandType.InlineType;

    private static TypeDefinitionHandle GetOuterTypeHandle(
        MetadataReader reader,
        TypeDefinitionHandle handle
    )
    {
        TypeDefinitionHandle current = handle;
        while (true)
        {
            TypeDefinition typeDef = reader.GetTypeDefinition(current);
            if (!typeDef.IsNested)
                return current;
            TypeDefinitionHandle declaring = typeDef.GetDeclaringType();
            if (declaring.IsNil)
                return current;
            current = declaring;
        }
    }

    private static string GetTypeDefFullName(MetadataReader reader, TypeDefinitionHandle handle)
    {
        TypeDefinition typeDef = reader.GetTypeDefinition(handle);
        string name = reader.GetString(typeDef.Name);
        if (typeDef.IsNested)
        {
            TypeDefinitionHandle declaring = typeDef.GetDeclaringType();
            if (!declaring.IsNil)
                return GetTypeDefFullName(reader, declaring) + "+" + name;
        }
        string ns = reader.GetString(typeDef.Namespace);
        return string.IsNullOrEmpty(ns) ? name : ns + "." + name;
    }

    private static string GetTypeRefFullName(MetadataReader reader, TypeReferenceHandle handle)
    {
        TypeReference typeRef = reader.GetTypeReference(handle);
        string name = reader.GetString(typeRef.Name);
        if (typeRef.ResolutionScope.Kind == HandleKind.TypeReference)
            return GetTypeRefFullName(reader, (TypeReferenceHandle)typeRef.ResolutionScope)
                + "+"
                + name;
        string ns = reader.GetString(typeRef.Namespace);
        return string.IsNullOrEmpty(ns) ? name : ns + "." + name;
    }

    private sealed class TypeEdgeSet(string outerNamespace)
    {
        public string OuterNamespace { get; } = outerNamespace;
        public HashSet<string> Targets { get; } = new(StringComparer.Ordinal);
    }

    private sealed class OpcodeTable
    {
        public static OpcodeTable Shared { get; } = new();

        private readonly OperandType?[] _singleByte = new OperandType?[256];
        private readonly OperandType?[] _twoByte = new OperandType?[256];

        private OpcodeTable()
        {
            foreach (
                FieldInfo field in typeof(OpCodes).GetFields(
                    BindingFlags.Public | BindingFlags.Static
                )
            )
            {
                if (field.GetValue(null) is not OpCode op)
                    continue;
                if (op.Size == 1)
                    _singleByte[unchecked((byte)op.Value)] = op.OperandType;
                else if (op.Size == 2 && ((op.Value >> 8) & 0xFF) == 0xFE)
                    _twoByte[op.Value & 0xFF] = op.OperandType;
            }
        }

        public OperandType ReadNextOperandType(ref BlobReader il)
        {
            byte first = il.ReadByte();
            if (first == 0xFE)
            {
                byte second = il.ReadByte();
                return _twoByte[second]
                    ?? throw new InvalidOperationException(
                        $"Unknown IL opcode 0xFE 0x{second:X2}."
                    );
            }
            return _singleByte[first]
                ?? throw new InvalidOperationException($"Unknown IL opcode 0x{first:X2}.");
        }

        public static void SkipOperand(ref BlobReader il, OperandType operandType)
        {
            switch (operandType)
            {
                case OperandType.InlineNone:
                    return;
                case OperandType.ShortInlineBrTarget:
                case OperandType.ShortInlineI:
                case OperandType.ShortInlineVar:
                    il.ReadByte();
                    return;
                case OperandType.InlineVar:
                    il.ReadUInt16();
                    return;
                case OperandType.InlineBrTarget:
                case OperandType.InlineField:
                case OperandType.InlineI:
                case OperandType.InlineMethod:
                case OperandType.InlineSig:
                case OperandType.InlineString:
                case OperandType.InlineTok:
                case OperandType.InlineType:
                case OperandType.ShortInlineR:
                    il.ReadInt32();
                    return;
                case OperandType.InlineI8:
                case OperandType.InlineR:
                    il.ReadInt64();
                    return;
                case OperandType.InlineSwitch:
                    int count = il.ReadInt32();
                    il.Offset += count * 4;
                    return;
                default:
                    throw new InvalidOperationException($"Unhandled operand type: {operandType}.");
            }
        }
    }

    private sealed class ReferenceCollector(
        MetadataReader metadataReader,
        string sourceOuterFullName,
        HashSet<string> targets
    ) : ISignatureTypeProvider<string, object?>
    {
        public void AddEntity(EntityHandle handle)
        {
            if (handle.IsNil)
                return;
            switch (handle.Kind)
            {
                case HandleKind.TypeDefinition:
                    RecordTypeDef((TypeDefinitionHandle)handle);
                    break;
                case HandleKind.TypeReference:
                    RecordTypeRef((TypeReferenceHandle)handle);
                    break;
                case HandleKind.TypeSpecification:
                    metadataReader
                        .GetTypeSpecification((TypeSpecificationHandle)handle)
                        .DecodeSignature(this, genericContext: null);
                    break;
                case HandleKind.MemberReference:
                    MemberReference member = metadataReader.GetMemberReference(
                        (MemberReferenceHandle)handle
                    );
                    AddEntity(member.Parent);
                    if (member.GetKind() == MemberReferenceKind.Field)
                        member.DecodeFieldSignature(this, genericContext: null);
                    else
                        member.DecodeMethodSignature(this, genericContext: null);
                    break;
                case HandleKind.MethodDefinition:
                    MethodDefinition method = metadataReader.GetMethodDefinition(
                        (MethodDefinitionHandle)handle
                    );
                    RecordTypeDef(method.GetDeclaringType());
                    method.DecodeSignature(this, genericContext: null);
                    break;
                case HandleKind.MethodSpecification:
                    MethodSpecification spec = metadataReader.GetMethodSpecification(
                        (MethodSpecificationHandle)handle
                    );
                    AddEntity(spec.Method);
                    spec.DecodeSignature(this, genericContext: null);
                    break;
                case HandleKind.FieldDefinition:
                    FieldDefinition field = metadataReader.GetFieldDefinition(
                        (FieldDefinitionHandle)handle
                    );
                    RecordTypeDef(field.GetDeclaringType());
                    field.DecodeSignature(this, genericContext: null);
                    break;
                case HandleKind.StandaloneSignature:
                    AddStandaloneSignature((StandaloneSignatureHandle)handle);
                    break;
                default:
                    break;
            }
        }

        public void AddStandaloneSignature(StandaloneSignatureHandle handle)
        {
            if (handle.IsNil)
                return;
            StandaloneSignature sig = metadataReader.GetStandaloneSignature(handle);
            switch (sig.GetKind())
            {
                case StandaloneSignatureKind.LocalVariables:
                    sig.DecodeLocalSignature(this, genericContext: null);
                    break;
                case StandaloneSignatureKind.Method:
                    sig.DecodeMethodSignature(this, genericContext: null);
                    break;
                default:
                    break;
            }
        }

        private void RecordTypeDef(TypeDefinitionHandle handle)
        {
            if (handle.IsNil)
                return;
            TypeDefinitionHandle outer = GetOuterTypeHandle(metadataReader, handle);
            RecordName(GetTypeDefFullName(metadataReader, outer));
        }

        private void RecordTypeRef(TypeReferenceHandle handle)
        {
            if (handle.IsNil)
                return;
            TypeReferenceHandle outer = handle;
            while (
                metadataReader.GetTypeReference(outer).ResolutionScope.Kind
                == HandleKind.TypeReference
            )
                outer = (TypeReferenceHandle)metadataReader.GetTypeReference(outer).ResolutionScope;
            RecordName(GetTypeRefFullName(metadataReader, outer));
        }

        private void RecordName(string fullName)
        {
            if (
                !string.IsNullOrEmpty(fullName)
                && !string.Equals(fullName, sourceOuterFullName, StringComparison.Ordinal)
            )
                targets.Add(fullName);
        }

        public string GetPrimitiveType(PrimitiveTypeCode typeCode) => string.Empty;

        public string GetTypeFromDefinition(
            MetadataReader reader,
            TypeDefinitionHandle handle,
            byte rawTypeKind
        )
        {
            RecordTypeDef(handle);
            return string.Empty;
        }

        public string GetTypeFromReference(
            MetadataReader reader,
            TypeReferenceHandle handle,
            byte rawTypeKind
        )
        {
            RecordTypeRef(handle);
            return string.Empty;
        }

        public string GetSZArrayType(string elementType) => elementType;

        public string GetPointerType(string elementType) => elementType;

        public string GetByReferenceType(string elementType) => elementType;

        public string GetGenericInstantiation(
            string genericType,
            ImmutableArray<string> typeArguments
        ) => genericType;

        public string GetArrayType(string elementType, ArrayShape shape) => elementType;

        public string GetGenericTypeParameter(object? genericContext, int index) => string.Empty;

        public string GetGenericMethodParameter(object? genericContext, int index) => string.Empty;

        public string GetModifiedType(string modifier, string unmodifiedType, bool isRequired) =>
            unmodifiedType;

        public string GetPinnedType(string elementType) => elementType;

        public string GetTypeFromSpecification(
            MetadataReader reader,
            object? genericContext,
            TypeSpecificationHandle handle,
            byte rawTypeKind
        )
        {
            reader.GetTypeSpecification(handle).DecodeSignature(this, genericContext);
            return string.Empty;
        }

        public string GetFunctionPointerType(MethodSignature<string> signature) => string.Empty;
    }
}
