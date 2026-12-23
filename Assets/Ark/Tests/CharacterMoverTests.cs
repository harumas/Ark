using Ark.Character;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Ark.Tests
{
    public sealed class CharacterMoverTests
    {
        private CharacterMover _Mover;

        [SetUp]
        public void SetUp()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);

            // 上面がy=0の床
            CreateBox(new Vector3(0f, -0.5f, 0f), new Vector3(40f, 1f, 40f));

            var body = new GameObject("Body", typeof(CapsuleCollider), typeof(Rigidbody));
            var capsule = body.GetComponent<CapsuleCollider>();
            capsule.radius = 0.38f;
            capsule.height = 1.88f;
            capsule.center = new Vector3(0f, 1f, 0f);
            body.GetComponent<Rigidbody>().isKinematic = true;
            body.transform.position = new Vector3(0f, 1f, 0f);

            _Mover = body.AddComponent<CharacterMover>();
            Physics.SyncTransforms();
        }

        [Test]
        public void 落ちると床の上に立つ()
        {
            Step(Vector3.zero, 40);

            Assert.That(_Mover.IsGrounded, Is.True);
            Assert.That(_Mover.transform.position.y, Is.EqualTo(0f).Within(0.1f));
        }

        [Test]
        public void 平らな床を進める()
        {
            Step(Vector3.zero, 40);
            Step(Vector3.forward * 0.05f, 40);

            Assert.That(_Mover.IsGrounded, Is.True);
            Assert.That(_Mover.transform.position.z, Is.EqualTo(2f).Within(0.01f));
        }

        [Test]
        public void 壁の手前で止まる()
        {
            CreateBox(new Vector3(0f, 2f, 2.5f), new Vector3(10f, 4f, 1f));
            Step(Vector3.zero, 40);
            Step(Vector3.forward * 0.05f, 80);

            Assert.That(_Mover.transform.position.z, Is.EqualTo(2f - 0.38f).Within(0.05f));
        }

        [Test]
        public void 低い段差は上がる()
        {
            CreateBox(new Vector3(0f, 0.15f, 4f), new Vector3(10f, 0.3f, 6f));
            Step(Vector3.zero, 40);
            Step(Vector3.forward * 0.05f, 60);

            Assert.That(_Mover.transform.position.z, Is.EqualTo(3f).Within(0.05f));
            Assert.That(_Mover.transform.position.y, Is.EqualTo(0.3f).Within(0.1f));
        }

        [Test]
        public void 高い段差は上がらない()
        {
            CreateBox(new Vector3(0f, 0.4f, 4f), new Vector3(10f, 0.8f, 6f));
            Step(Vector3.zero, 40);
            Step(Vector3.forward * 0.05f, 60);

            Assert.That(_Mover.transform.position.z, Is.LessThan(1f));
            Assert.That(_Mover.transform.position.y, Is.EqualTo(0f).Within(0.1f));
        }

        private void Step(Vector3 side, int count)
        {
            for (var i = 0; i < count; i++)
            {
                _Mover.Move(side + Vector3.down * 0.05f);
                Physics.SyncTransforms();
            }
        }

        private static void CreateBox(Vector3 center, Vector3 size)
        {
            var box = new GameObject("Box", typeof(BoxCollider));
            box.transform.position = center;
            box.transform.localScale = size;
            Physics.SyncTransforms();
        }
    }
}
