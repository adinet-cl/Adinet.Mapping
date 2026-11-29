using AutoMapper;

var config = new MapperConfiguration(cfg => cfg.CreateMap<Message, LabeledMessage>()
    .ForMember(d => d.Label, opt => opt.MapFrom((src, dest, previous, context) => LabelFor(src, context))));
config.AssertConfigurationIsValid();
var mapper = config.CreateMapper();
var source = new Message(42);

foreach (var label in new[] { "first", "second" })
{
    var result = mapper.Map<LabeledMessage>(source, options => options.Items["label"] = label);
    if (result.Id != 42 || result.Label != $"{label}:42")
        throw new InvalidOperationException("Context was not applied to this map call.");
}
Console.WriteLine("PER_CALL_ITEMS_PASS");

static string LabelFor(Message value, ResolutionContext context) => $"{context.Items["label"]}:{value.Id}";

public sealed record Message(int Id);
public sealed class LabeledMessage
{
    public int Id { get; set; }
    public string? Label { get; set; }
}
