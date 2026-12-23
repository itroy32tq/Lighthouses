using Arch.Core;
using NUnit.Framework;

namespace Lighthouses.Systems.Tests
{
    /// <summary>
    /// Proves that the same sources build and run against Arch both in Unity and under <c>dotnet test</c>.
    /// </summary>
    public class ArchSmokeTests
    {
        private struct Points
        {
            public int Value;
        }

        [Test]
        public void Query_SumsValuesOfAllEntities()
        {
            var world = World.Create();
            try
            {
                world.Create(new Points { Value = 2 });
                world.Create(new Points { Value = 3 });
                world.Create(new Points { Value = 4 });

                QueryDescription all = new QueryDescription().WithAll<Points>();
                int total = 0;
                world.Query(in all, (ref Points points) => total += points.Value);

                Assert.That(total, Is.EqualTo(9));
            }
            finally
            {
                World.Destroy(world);
            }
        }
    }
}
