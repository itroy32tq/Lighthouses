using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Lighthouses.Model.Tests
{
    /// <summary>
    /// The contract shared by every typed id (ADR 0002), checked on each of them.
    /// </summary>
    [TestFixture(typeof(CardId))]
    [TestFixture(typeof(LighthouseId))]
    [TestFixture(typeof(KeeperId))]
    [TestFixture(typeof(Seat))]
    public class IdTests<TId>
        where TId : struct, IEquatable<TId>, IComparable<TId>
    {
        private static TId Create(int number)
        {
            try
            {
                return (TId)Activator.CreateInstance(typeof(TId), number)!;
            }
            catch (System.Reflection.TargetInvocationException exception) when (exception.InnerException != null)
            {
                throw exception.InnerException;
            }
        }

        private static TId None => (TId)typeof(TId).GetProperty("None")!.GetValue(null)!;

        private static bool IsNone(TId id) => (bool)typeof(TId).GetProperty("IsNone")!.GetValue(id)!;

        private static int Number(TId id)
        {
            try
            {
                return (int)typeof(TId).GetProperty("Number")!.GetValue(id)!;
            }
            catch (System.Reflection.TargetInvocationException exception) when (exception.InnerException != null)
            {
                throw exception.InnerException;
            }
        }

        private static bool OperatorEquals(TId left, TId right) =>
            (bool)typeof(TId).GetMethod("op_Equality")!.Invoke(null, new object[] { left, right })!;

        [Test]
        public void Default_IsNone()
        {
            Assert.That(default(TId), Is.EqualTo(None));
            Assert.That(IsNone(default(TId)), Is.True);
        }

        [Test]
        public void NumberZero_IsNotNone()
        {
            TId first = Create(0);

            Assert.That(IsNone(first), Is.False);
            Assert.That(first, Is.Not.EqualTo(None));
        }

        [TestCase(0)]
        [TestCase(7)]
        [TestCase(int.MaxValue - 1)]
        public void Number_ReturnsTheNumberGiven(int number)
        {
            Assert.That(Number(Create(number)), Is.EqualTo(number));
        }

        [Test]
        public void Number_OfNone_Throws()
        {
            Assert.Throws<InvalidOperationException>(() => Number(None));
        }

        [TestCase(-1)]
        [TestCase(int.MinValue)]
        [TestCase(int.MaxValue)]
        public void Create_WithNumberOutOfRange_Throws(int number)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => Create(number));
        }

        [Test]
        public void Equality_IsByValue()
        {
            Assert.That(Create(3), Is.EqualTo(Create(3)));
            Assert.That(Create(3).Equals(Create(4)), Is.False);
            Assert.That(OperatorEquals(Create(3), Create(3)), Is.True);
            Assert.That(OperatorEquals(Create(3), Create(4)), Is.False);
            Assert.That(Create(3).GetHashCode(), Is.EqualTo(Create(3).GetHashCode()));
            Assert.That(Create(3).Equals((object)Create(3)), Is.True);
            Assert.That(Create(3).Equals(null), Is.False);
        }

        [Test]
        public void Sorting_OrdersByNumber_WithNoneFirst()
        {
            var ids = new List<TId> { Create(2), None, Create(0), Create(10) };

            ids.Sort();

            Assert.That(ids, Is.EqualTo(new[] { None, Create(0), Create(2), Create(10) }));
        }

        [Test]
        public void ToString_NamesTheIdAndItsNumber()
        {
            string text = Create(5).ToString()!;
            string none = None.ToString()!;

            Assert.That(text, Does.EndWith(" 5"));
            Assert.That(none, Does.EndWith(" None"));
            Assert.That(text.Split(' ').First(), Is.EqualTo(none.Split(' ').First()));
        }
    }
}
