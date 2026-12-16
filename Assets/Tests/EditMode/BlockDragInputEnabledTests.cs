using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Gameplay.BlockDrag;

namespace Tests.EditMode
{
    /// <summary>
    /// EditMode không chạy OnEnable/OnDisable của MonoBehaviour thường, nên gọi trực tiếp qua reflection.
    /// Vòng đời thật (GameSceneFlow bật/tắt input) được kiểm tra trong Play mode.
    /// </summary>
    public class BlockDragInputEnabledTests
    {
        private GameObject go;
        private BlockDragInput input;
        private bool? lastValue;

        [SetUp]
        public void SetUp()
        {
            go = new GameObject("DragInput_Test");
            input = go.AddComponent<BlockDragInput>();
            lastValue = null;
            input.OnInputEnabledChanged += v => lastValue = v;
        }

        [TearDown]
        public void TearDown()
        {
            if (go != null) Object.DestroyImmediate(go);
        }

        private void Invoke(string method)
        {
            MethodInfo info = typeof(BlockDragInput).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(info, $"Không tìm thấy {method}");
            info.Invoke(input, null);
        }

        [Test]
        public void OnDisable_RaisesInputEnabledChangedFalse()
        {
            Invoke("OnDisable");

            Assert.AreEqual(false, lastValue);
        }

        [Test]
        public void OnEnable_RaisesInputEnabledChangedTrue()
        {
            Invoke("OnEnable");

            Assert.AreEqual(true, lastValue);
        }

        [Test]
        public void IsInputEnabled_ReflectsComponentState()
        {
            Assert.IsTrue(input.IsInputEnabled);

            go.SetActive(false);

            Assert.IsFalse(input.IsInputEnabled);
        }
    }
}
