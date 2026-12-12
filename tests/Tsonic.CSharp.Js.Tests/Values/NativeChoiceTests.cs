using System;
using Tsonic.CSharp.Runtime;
using Xunit;

namespace Tsonic.CSharp.Js.Tests;

public sealed class NativeChoiceTests
{
    private sealed class OpenClrObject { }
    private union ExternalInput(OpenClrObject, string);
    private union ReferenceInput(JSObject, string);
    private union Key(double, ulong, ReferenceInput);

    [Fact]
    public void ObjectAndCollectionOperationsSeeTheSameNativePayload()
    {
        var backing = new JSObject();
        backing["key"] = "value";
        ReferenceInput reference = backing;
        Key choice = reference;
        object erased = choice;
        Assert.True(Object.@is(erased, backing));
        Assert.Equal("key", Object.keys(erased)[0]);
        Assert.True(Object.@is((Key)ulong.MaxValue, ulong.MaxValue));
        Assert.False(Object.@is((Key)ulong.MaxValue, ulong.MaxValue - 1));
        Assert.False(Object.@is((Key)(-0d), 0d));
        Assert.True(Object.@is(default(Key), null));
        var keys = new Map<object?, string>();
        keys.set(erased, "reference").set((Key)ulong.MaxValue, "integer").set(default(Key), "absent");
        Assert.Equal("reference", keys.get(backing));
        Assert.Equal("integer", keys.get(ulong.MaxValue));
        Assert.Null(keys.get(ulong.MaxValue - 1));
        Assert.Equal("absent", keys.get(null));
        Assert.Same(backing, System.Linq.Enumerable.First(keys.keys()));
    }

    [Fact]
    public void NativeArraySearchAndJoinUsePayloadsButKeepTheirOwnEqualityRules()
    {
        var entries = JSArray<Key>.of([double.NaN, ulong.MaxValue, default]);
        Assert.Equal(-1, entries.indexOf(double.NaN));
        Assert.True(entries.includes(double.NaN));
        Assert.Equal(1, entries.indexOf(ulong.MaxValue));
        Assert.Equal(2, entries.indexOf(default));
        Assert.Equal("NaN|18446744073709551615|", entries.join("|"));
    }

    [Fact]
    public void SearchingReferenceAlternativesDoesNotBoxTheUnion()
    {
        ReferenceInput first = new JSObject();
        var values = JSArray<ReferenceInput>.of([first, "text"]);
        var keys = new Map<ReferenceInput, string>();
        keys.set(first, "ready");
        static int Count(JSArray<ReferenceInput> items, Map<ReferenceInput, string> stored, ReferenceInput sought)
        {
            var count = 0;
            for (var index = 0; index < 1024; index++)
                if (items.indexOf(sought) == 0 && stored.has(sought)) count++;
            return count;
        }
        _ = Count(values, keys, first);
        var before = GC.GetAllocatedBytesForCurrentThread();
        var matches = Count(values, keys, first);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(1024, matches);
        Assert.Equal(0, allocated);
    }

    [Fact]
    public void BroadOperationsConsumeThePayload()
    {
        JsonScalar choice = "ready";
        var value = TsValue.from(choice.Value);
        Assert.Equal("ready", value.unwrap());
        Assert.Equal(5, value.ReadDynamicSlot("length").unwrap());
        Assert.Equal("string", TsValue.ApplyDynamicTypeof(value));
        Assert.Throws<TypeError>(() => TsValue.CastDynamic<bool>(value));
    }

    [Fact]
    public void DefaultUsesTheOneNativeAbsence()
    {
        JsonScalar choice = default;
        var value = TsValue.from(choice.Value);
        Assert.True(value.isUndefined());
        Assert.Equal("fallback", TsValue.ApplyDynamicLogical(value, "??", () => "fallback").unwrap());
        Assert.Equal("object", TsValue.ApplyDynamicTypeof(value));
    }

    [Fact]
    public void DynamicOperatorsRejectAnOpenClrPayload()
    {
        ExternalInput choice = new OpenClrObject();
        var value = choice.Value;
        Assert.Throws<NotSupportedException>(() => TsValue.from(value));
        Assert.Throws<NotSupportedException>(() => TsValue.ApplyDynamicTypeof(value));
        Assert.Throws<NotSupportedException>(() => TsValue.ApplyDynamicBinary(value, "+", 1));
        Assert.Throws<NotSupportedException>(() => TsValue.ApplyDynamicBinaryBoolean(value, "===", value));
        Assert.Throws<NotSupportedException>(() => TsValue.ApplyDynamicUnaryBoolean(value, "!"));
    }
}
