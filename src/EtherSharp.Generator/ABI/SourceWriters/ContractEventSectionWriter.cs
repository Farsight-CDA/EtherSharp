using EtherSharp.Generator.ABI.Members;
using EtherSharp.Generator.ABI.SourceWriters.Components;
using EtherSharp.Generator.ABI.Util;
using EtherSharp.Generator.SyntaxElements;
using EtherSharp.Generator.Util;
using System.Text;

namespace EtherSharp.Generator.ABI.SourceWriters;

internal sealed class ContractEventSectionWriter(EventTypeWriter eventTypeWriter)
{
    private readonly EventTypeWriter _eventTypeWriter = eventTypeWriter;

    public void GenerateContractEventSection(InterfaceBuilder interfaceBuilder, string @namespace,
        string contractName, IEnumerable<EventAbiMember> eventMembers)
    {
        string namespacePrefix = String.IsNullOrEmpty(@namespace) ? String.Empty : $"{@namespace}.";
        var sectionBuilder = new ClassBuilder("Logs")
            .AddBaseType("EtherSharp.Contract.Sections.ILogsSection", true)
            .AddRawContent("private Logs() {}");

        var eventsModuleBuilder = new StringBuilder();
        eventsModuleBuilder.AppendLine(
            $$"""    
            public readonly ref struct EventsModule
            {
                private readonly {{contractName}} contract;

                public EventsModule({{contractName}} contract)
                {
                    this.contract = contract;
                }
                public EventsModule()
                {
                    throw new NotSupportedException();
                }
            """
        );

        var topics = eventMembers
            .Select(static member =>
            {
                byte[] topic = member.GetEventTopic(out string signature);
                return (Member: member, Signature: signature, Topic: topic);
            })
            .GroupBy(static item => HexUtils.ToHexStringUpper(item.Topic))
            .Select(static group =>
            {
                var (member, signature, topic) = group.First();
                return (Name: NameUtils.ToValidClassName(member.Name), Signature: signature, Topic: topic, Members: group);
            })
            .ToArray();
        var topicsByName = topics.ToLookup(static topic => topic.Name);

        var topicClassNames = new List<string>();

        foreach(var (name, eventSignature, topicBytes, members) in topics)
        {
            string eventTypeName = topicsByName[name].Count() == 1
                ? name
                : $"{name}_{HexUtils.ToHexStringUpper(topicBytes.AsSpan(0, 4))}";
            if(!eventTypeName.EndsWith("Event"))
            {
                eventTypeName += "Event";
            }

            topicClassNames.Add(eventTypeName);

            var typeBuilder = _eventTypeWriter.GenerateEventType(
                eventTypeName,
                [.. members.Select(static item => item.Member)],
                out var supportedTopicCounts
            );

            typeBuilder.AddRawContent(
                $$"""
                    /// <summary>
                    /// Event signature used to calculate the event topic.
                    /// </summary>
                    public const string Signature = "{{eventSignature}}";
                    /// <summary>
                    /// Event topic based on signature: {{eventSignature}}
                    /// </summary>
                    public static ReadOnlyMemory<byte> TopicBytes { get; } 
                        = new byte[] { {{String.Join(",", topicBytes)}} };
                    /// <summary>
                    /// Hex encoded event topic based on signature: {{eventSignature}}
                    /// </summary>
                    public const string TopicHex = "0x{{HexUtils.ToHexStringLower(topicBytes)}}";
                    /// <summary>
                    /// Parsed 32-byte event topic based on signature: {{eventSignature}}
                    /// </summary>
                    public static EtherSharp.Types.Bytes32 Topic { get; } = EtherSharp.Types.Bytes32.Parse(TopicHex);
                    /// <summary>
                    /// Supported topic counts when decoding event.
                    /// </summary>
                    public static ReadOnlyMemory<int> SupportedTopicCounts { get; } 
                        = new int[] { {{String.Join(",", supportedTopicCounts)}} };
                    """
            );

            eventsModuleBuilder.AppendLine(
                $"""
                    public readonly EtherSharp.Client.Modules.Events.IConfiguredEventsModule<{namespacePrefix}{contractName}.Logs.{eventTypeName}> {eventTypeName}
                        => contract.GetClient()
                            .Events<{namespacePrefix}{contractName}.Logs.{eventTypeName}>()
                            .WithContracts(contract)
                            .WithTopic0({namespacePrefix}{contractName}.Logs.{eventTypeName}.Topic);
                    """
            );

            sectionBuilder.AddInnerType(typeBuilder);
        }

        var getAllTopicsFunction = new FunctionBuilder("GetTopics")
            .WithIsStatic(true)
            .WithVisibility(FunctionVisibility.Public)
            .WithReturnTypeRaw("ReadOnlyMemory<byte>[]");

        getAllTopicsFunction.AddStatement(
            $"""
                return [
            {String.Join(",\n", topicClassNames.Select(x => $"       {x}.TopicBytes"))}
                ]
            """
        );

        eventsModuleBuilder.AppendLine("}");
        sectionBuilder.AddRawContent(eventsModuleBuilder.ToString());
        sectionBuilder.AddFunction(getAllTopicsFunction);
        interfaceBuilder.AddInnerType(sectionBuilder);
    }
}
