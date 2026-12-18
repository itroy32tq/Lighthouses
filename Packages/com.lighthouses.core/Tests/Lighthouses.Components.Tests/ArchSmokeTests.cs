using Arch.Core;
using NUnit.Framework;

namespace Lighthouses.Components.Tests
{
    /// <summary>
    /// Proves that the same sources build and run against Arch both in Unity and under <c>dotnet test</c>.
    /// </summary>
    public class ArchSmokeTests
    {
        [Test]
        public void Query_SumsPointsOfAllKeepers()
        {
            World world = World.Create();
            try
            {
                world.Create(new Keeper { Points = 2 });
                world.Create(new Keeper { Points = 3 });
                world.Create(new Keeper { Points = 4 });

                QueryDescription keepers = new QueryDescription().WithAll<Keeper>();
                int total = 0;
                world.Query(in keepers, (ref Keeper keeper) => total += keeper.Points);

                Assert.That(total, Is.EqualTo(9));
            }
            finally
            {
                World.Destroy(world);
            }
        }
    }
}
