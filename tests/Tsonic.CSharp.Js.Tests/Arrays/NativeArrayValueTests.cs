using System;
using Tsonic.CSharp.Runtime;
using Xunit;

namespace Tsonic.CSharp.Js.Tests;

public class NativeArrayValueTests
{
    [Fact]
    public void TypedErasedArraysRetainNativeBackingIdentityAndMutation()
    {
        var backing = JSArray<string>.of(["first"]);
        var erased = TsValue.from(backing);
        var copied = erased;
        Assert.True(erased.IsArray());
        Assert.Same(backing, TsValue.CastDynamic<JSArray<string>>(copied));
        TsValue.CastDynamic<JSArray<string>>(copied).push("second");
        Assert.Equal(2, backing.length);
        Assert.Equal("second", backing[1]);
        Assert.Equal(2, erased.ArrayLength);
        Assert.Equal("first,second", Globals.String(erased));
        Assert.Equal("[\"first\",\"second\"]", JSON.stringify(erased));
        var different = TsValue.from(JSArray<TsValue>.of([TsValue.from("first")]));
        Assert.Throws<TypeError>(() => TsValue.CastDynamic<JSArray<string>>(different));
    }

    [Fact]
    public void ErasureRecoveryAndLengthHaveNoAdditionalAllocation()
    {
        var backing = JSArray<string>.of(["first"]);
        for (var index = 0; index < 1000; index++) TsValue.CastDynamic<JSArray<string>>(TsValue.from(backing));
        var before = GC.GetAllocatedBytesForCurrentThread();
        var matches = 0;
        for (var index = 0; index < 1000; index++)
        {
            var erased = TsValue.from(backing);
            if (erased.IsArray() && erased.ArrayLength == 1 && ReferenceEquals(backing, TsValue.CastDynamic<JSArray<string>>(erased))) matches++;
        }
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(1000, matches);
        Assert.Equal(0, allocated);
    }

    private union ArrayElement(JSArray<string>, ulong, string);

    [Fact]
    public void TypedArrayTransfersKeepTheTypeAndDynamicReadsExposeOnlyThePayload()
    {
        var reference = JSArray<string>.of(["shared"]);
        var values = JSArray<ArrayElement>.of([reference, ulong.MaxValue, default]);
        var mapped = JSArray<int>.of([1]).flatMap<ArrayElement>((_, _, _) => values);
        Assert.Same(reference, mapped[0].Value);
        Assert.Equal(ulong.MaxValue, mapped[1].Value);
        Assert.Null(mapped[2].Value);
        IDynamicArray dynamicArray = values;
        Assert.True(dynamicArray.TryGetAt(0, out var element));
        Assert.Same(reference, element);
        Assert.True(dynamicArray.TryReadDynamicSlot("1", out var maximum));
        Assert.Equal(ulong.MaxValue, maximum);
        Assert.True(dynamicArray.TryGetAt(2, out var absent));
        Assert.Null(absent);
        foreach (var entry in dynamicArray.Entries())
            Assert.Same(values[int.Parse(entry.Key)].Value, entry.Value);
        ArrayElement text = "updated";
        Assert.True(dynamicArray.TrySetAt(2, text));
        Assert.Equal("updated", values[2].Value);
        IDynamicArray strings = reference;
        Assert.True(strings.TrySetAt(0, text));
        Assert.Equal("updated", reference[0]);
        Assert.False(strings.TrySetAt(0, values[1]));
        Assert.Equal("updated", reference[0]);
        var count = 0;
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var index = 0; index < 1024; index++)
            if (dynamicArray.TryGetAt(0, out var current) && ReferenceEquals(reference, current)) count++;
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(1024, count);
        Assert.Equal(0, allocated);
    }

    [Fact]
    public void NativeUnionElementsRetainNestedArraysAbsenceAndExactWidths()
    {
        var nested = JSArray<string>.of(["first"]);
        var values = JSArray<ArrayElement>.of([nested, ulong.MaxValue, default]);
        var erased = TsValue.from(values);
        var selected = erased.ReadDynamicElement(0);
        Assert.True(selected.IsArray());
        Assert.Same(nested, TsValue.CastDynamic<JSArray<string>>(selected));
        nested.push("second");
        Assert.Equal(2, selected.ArrayLength);
        Assert.Equal(ulong.MaxValue, TsValue.CastDynamic<ulong>(erased.ReadDynamicElement(1)));
        Assert.True(erased.ReadDynamicElement(2).isUndefined());
        Assert.Equal("first,second,18446744073709551615,", Globals.String(erased));
        Assert.Equal("[[\"first\",\"second\"],18446744073709551615,null]", JSON.stringify(erased));
    }
}
