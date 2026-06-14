using NUnit.Framework;
using Spellships.Ship;

namespace Spellships.Tests.EditMode
{
    public class SpawnSlotAllocatorTests
    {
        // SpawnSlotAllocator holds static pool state, and its [RuntimeInitializeOnLoadMethod]
        // reset only fires at Play-mode start — not between EditMode tests. Releasing a range
        // well past anything these tests acquire frees every slot (out-of-range Release is a
        // no-op), so each test starts from a pristine, all-free pool.
        private const int DrainRange = 64;

        [SetUp]
        public void ResetPool()
        {
            for (int slot = 0; slot < DrainRange; slot++)
            {
                SpawnSlotAllocator.Release(slot);
            }
        }

        [Test]
        public void Acquire_FirstSlot_IsZero()
        {
            Assert.AreEqual(0, SpawnSlotAllocator.Acquire());
        }

        [Test]
        public void Acquire_HandsOutSequentialSlots()
        {
            Assert.AreEqual(0, SpawnSlotAllocator.Acquire());
            Assert.AreEqual(1, SpawnSlotAllocator.Acquire());
            Assert.AreEqual(2, SpawnSlotAllocator.Acquire());
        }

        [Test]
        public void Release_ThenAcquire_ReusesLowestFreedSlot()
        {
            SpawnSlotAllocator.Acquire(); // 0
            SpawnSlotAllocator.Acquire(); // 1
            SpawnSlotAllocator.Acquire(); // 2

            SpawnSlotAllocator.Release(1);

            Assert.AreEqual(1, SpawnSlotAllocator.Acquire());
        }

        [Test]
        public void Release_PrefersLowestAmongMultipleFreed()
        {
            SpawnSlotAllocator.Acquire(); // 0
            SpawnSlotAllocator.Acquire(); // 1
            SpawnSlotAllocator.Acquire(); // 2

            SpawnSlotAllocator.Release(2);
            SpawnSlotAllocator.Release(0);

            // Lowest free slot wins regardless of the order they were released in.
            Assert.AreEqual(0, SpawnSlotAllocator.Acquire());
            Assert.AreEqual(2, SpawnSlotAllocator.Acquire());
        }

        [Test]
        public void Release_OutOfRange_IsNoOp()
        {
            Assert.DoesNotThrow(() =>
            {
                SpawnSlotAllocator.Release(-1);
                SpawnSlotAllocator.Release(999);
            });

            Assert.AreEqual(0, SpawnSlotAllocator.Acquire());
        }

        [Test]
        public void Release_AlreadyFreeSlot_IsHarmless()
        {
            SpawnSlotAllocator.Release(0); // already free after SetUp

            Assert.AreEqual(0, SpawnSlotAllocator.Acquire());
        }
    }
}
