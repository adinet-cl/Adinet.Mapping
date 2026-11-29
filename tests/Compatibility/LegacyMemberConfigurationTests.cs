using System;
using System.Linq.Expressions;
using NUnit.Framework;

namespace Compatibility;

public class LegacyMemberConfigurationTests
{
    [Test]
    public void Existing_implementations_keep_the_original_member_configuration_contract()
    {
        var implementation = new LegacyOptions();
        AutoMapper.IMemberConfigurationExpression<string, object, string> options = implementation;

        options.MapFrom(s => s.Length);
        Assert.That(implementation.Source!.Compile().DynamicInvoke("test"), Is.EqualTo(4));

        options.MapFrom<string>(null!);
        Assert.That(implementation.Source, Is.Null);

        Assert.Throws<NotSupportedException>(() => options.MapFrom((s, d, previous, ctx) => s));
        options.Ignore();
        Assert.That(implementation.Ignored, Is.True);
    }

    private sealed class LegacyOptions : AutoMapper.IMemberConfigurationExpression<string, object, string>
    {
        public LambdaExpression? Source { get; private set; }
        public bool Ignored { get; private set; }

        public void MapFrom<TResult>(Expression<Func<string, TResult>> source) => Source = source;
        public void Ignore() => Ignored = true;
    }
}
