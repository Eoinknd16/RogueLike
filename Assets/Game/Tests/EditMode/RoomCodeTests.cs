using NUnit.Framework;
using Roguelike.Net;

namespace Roguelike.Tests
{
    public class RoomCodeTests
    {
        [TestCase("203.0.113.9", "192.168.178.51", 7777)]
        [TestCase("255.255.255.255", "10.0.0.1", 65535)]
        [TestCase("1.0.0.0", "172.16.0.250", 1)]
        public void ACodeSaysWhereTheGameIs(string outside, string home, int port)
        {
            string code = RoomCode.Make(outside, home, port);
            StringAssert.IsMatch("^[A-HJ-NP-Z2-9]{4}(-[A-HJ-NP-Z2-9]{4}){3}$", code);
            Assert.IsTrue(RoomCode.TryRead(code, out string o, out string h, out int p));
            Assert.AreEqual((outside, home, port), (o, h, p));
        }

        [Test]
        public void ItCanBeTypedAnyOldHow()
        {
            string code = RoomCode.Make("203.0.113.9", "192.168.178.51", 7777);
            Assert.IsTrue(RoomCode.TryRead("  " + code.ToLowerInvariant().Replace('-', ' ') + "\n", out string o, out _, out _));
            Assert.AreEqual("203.0.113.9", o);
            Assert.IsTrue(RoomCode.TryRead(code.Replace("-", ""), out _, out _, out int port));
            Assert.AreEqual(7777, port);
        }

        [TestCase("")]
        [TestCase(null)]
        [TestCase("192.168.1.20")]
        [TestCase("192.168.1.20:7777")]
        [TestCase("ABCD-EFGH-JKLM-NPQ")]
        [TestCase("ABCD-EFGH-JKLM-NPQRS")]
        [TestCase("ABCD-EFGH-JKLM-NPQ0")]
        public void AnythingElseIsnt(string typed) => Assert.IsFalse(RoomCode.TryRead(typed, out _, out _, out _));

        [Test]
        public void NoCodeForNowhere()
        {
            Assert.IsNull(RoomCode.Make("not an address", "192.168.1.2", 7777));
            Assert.IsNull(RoomCode.Make(null, "192.168.1.2", 7777));
        }

        [TestCase("192.168.1.20", "192.168.1.20", 7777)]
        [TestCase(" 192.168.1.20:7790 ", "192.168.1.20", 7790)]
        [TestCase("localhost", "127.0.0.1", 7777)]
        public void AnAddressStillWorks(string typed, string ip, int port)
        {
            Assert.IsTrue(NetcodeLink.TryAddress(typed, 7777, out string i, out int p));
            Assert.AreEqual((ip, port), (i, p));
        }

        [TestCase("")]
        [TestCase("192.168.1")]
        [TestCase("192.168.1.20:99999")]
        [TestCase("ABCD-EFGH")]
        public void OrDoesnt(string typed) => Assert.IsFalse(NetcodeLink.TryAddress(typed, 7777, out _, out _));
    }
}
