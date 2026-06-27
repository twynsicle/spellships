using NUnit.Framework;
using Spellships.Session;

namespace Spellships.Tests.EditMode
{
    public class PlayerNameTests
    {
        [Test]
        public void Sanitize_TrimsSurroundingWhitespace()
        {
            Assert.AreEqual("Ada", PlayerName.Sanitize("  Ada  "));
        }

        [Test]
        public void Sanitize_TruncatesToMaxLength()
        {
            string tooLong = new string('x', PlayerName.MaxLength + 5);
            Assert.AreEqual(PlayerName.MaxLength, PlayerName.Sanitize(tooLong).Length);
        }

        [Test]
        public void Sanitize_BlankOrNull_ReturnsEmpty()
        {
            // The server treats empty as "no change", so a player can never go nameless.
            Assert.AreEqual(string.Empty, PlayerName.Sanitize(null));
            Assert.AreEqual(string.Empty, PlayerName.Sanitize(""));
            Assert.AreEqual(string.Empty, PlayerName.Sanitize("    "));
        }

        [Test]
        public void Sanitize_KeepsAValidName()
        {
            Assert.AreEqual("Captain", PlayerName.Sanitize("Captain"));
        }
    }
}
