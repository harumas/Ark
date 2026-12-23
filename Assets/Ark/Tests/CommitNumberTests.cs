using System.IO;
using Ark.Diagnostics;
using Ark.Diagnostics.Editor;
using NUnit.Framework;
using UnityEngine;

namespace Ark.Tests
{
    public sealed class CommitNumberTests
    {
        [Test]
        public void 整数か不明のどちらかを返す()
        {
            Assert.That(CommitNumber.Read(), Does.Match(@"^(\d+\+?|\?)$"));
        }

        [Test]
        public void ビルド用のファイルを書き出して消せる()
        {
            var expected = CommitNumber.Read();

            if (expected == CommitNumber.Unknown)
            {
                Assert.Ignore("gitの管理下にないため確認できません");
            }

            try
            {
                CommitNumberBuild.Write();
                Assert.That(Resources.Load<TextAsset>(CommitNumber.ResourceName).text, Is.EqualTo(expected));
            }
            finally
            {
                CommitNumberBuild.Clear();
            }

            Assert.That(Directory.Exists("Assets/ArkGenerated"), Is.False);
        }
    }
}
