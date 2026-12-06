using NUnit.Framework;
using FeshX.MotionBridge.Editor.Json;

namespace FeshX.MotionBridge.Tests
{
    public class JsonTests
    {
        [Test]
        public void ParsesNestedDocumentAndAssignsPaths()
        {
            JsonValue root = JsonParser.Parse("{\"a\":[1,{\"b\":\"c\"}],\"d\":true,\"e\":null}");

            Assert.AreEqual(JsonKind.Object, root.Kind);
            Assert.AreEqual(2, root["a"].Count);
            Assert.AreEqual(1d, root["a"].Elements[0].NumberValue);
            Assert.AreEqual("c", root["a"].Elements[1]["b"].StringValue);
            Assert.AreEqual("$.a[1].b", root["a"].Elements[1]["b"].Path);
            Assert.AreEqual(JsonKind.Bool, root["d"].Kind);
            Assert.AreEqual(JsonKind.Null, root["e"].Kind);
        }

        [Test]
        public void RejectsDuplicateKeys()
        {
            Assert.Throws<JsonParseException>(() => JsonParser.Parse("{\"a\":1,\"a\":2}"));
        }

        [Test]
        public void RejectsTrailingComma()
        {
            Assert.Throws<JsonParseException>(() => JsonParser.Parse("[1,2,]"));
        }

        [Test]
        public void RejectsLeadingZero()
        {
            Assert.Throws<JsonParseException>(() => JsonParser.Parse("01"));
        }

        [Test]
        public void RejectsUnterminatedString()
        {
            Assert.Throws<JsonParseException>(() => JsonParser.Parse("\"abc"));
        }

        [Test]
        public void DecodesUnicodeEscape()
        {
            JsonValue root = JsonParser.Parse("{\"k\":\"\\u4e2d\\u6587\"}");
            Assert.AreEqual("中文", root["k"].StringValue);
        }

        [Test]
        public void RejectsContentAfterDocument()
        {
            Assert.Throws<JsonParseException>(() => JsonParser.Parse("{} {}"));
        }
    }
}
