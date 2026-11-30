using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace WallGame.Tests
{
    public class BoardInteractionTests
    {
        [UnityTest]
        public IEnumerator OpeningBoardRendersAndResolvesAnAssignedProvisionCard()
        {
            yield return SceneManager.LoadSceneAsync("WallGame", LoadSceneMode.Single);
            yield return null;
            Canvas.ForceUpdateCanvases();

            var modal = Active("BoardCanvas").transform.Find("Table/Modal");
            var slot = Active("Slot_0");
            Assert.That(slot.GetComponentInChildren<RawImage>().texture, Is.Not.Null, "The provision illustration must be loaded.");
            Assert.That(RenderedMesh(slot.transform.Find("Print/Durability")).vertexCount, Is.GreaterThan(4));

            var field = (RectTransform)Active("FrontLines").transform;
            float wallBand = field.rect.yMin + field.rect.height * .1f;
            Assert.That(RenderedMesh(field).vertices.Any(vertex => vertex.y < wallBand), Is.True,
                "The wall itself must draw geometry below the threat lanes.");
            AssertLabel(Active("TurnReadout").transform, "1");

            Click("Slot_0");
            yield return null;
            AssertLabel(modal, "0 / 1");
            Click("노동자 배정Plus");
            yield return null;
            AssertLabel(modal, "1 / 1");
            Click("Done");
            yield return null;
            Assert.That(modal.gameObject.activeSelf, Is.False);

            Click("EndTurn");
            yield return null;
            AssertLabel(modal, "1턴 결산");
            Click("Continue");
            yield return null;
            Assert.That(modal.gameObject.activeSelf, Is.False);
            AssertLabel(Active("TurnReadout").transform, "2");
        }

        static GameObject Active(string name)
        {
            var found = GameObject.Find(name);
            Assert.That(found, Is.Not.Null, $"Expected active UI element '{name}'.");
            return found;
        }

        static Mesh RenderedMesh(Transform graphic)
        {
            Assert.That(graphic, Is.Not.Null);
            var renderer = graphic.GetComponent<CanvasRenderer>();
            Assert.That(renderer, Is.Not.Null, $"Missing CanvasRenderer on {graphic.name}.");
            var mesh = renderer.GetMesh();
            Assert.That(mesh, Is.Not.Null, $"No rendered mesh on {graphic.name}.");
            return mesh;
        }

        static void AssertLabel(Transform parent, string expected)
        {
            Assert.That(parent.GetComponentsInChildren<Text>().Select(label => label.text), Does.Contain(expected));
        }

        static void Click(string name)
        {
            Canvas.ForceUpdateCanvases();
            var button = Active(name).GetComponent<Button>();
            Assert.That(button, Is.Not.Null, $"Missing button on {name}.");
            Assert.That(button.IsInteractable(), Is.True, $"{name} is disabled.");
            var rect = (RectTransform)button.transform;
            var pointer = new PointerEventData(EventSystem.current)
            {
                button = PointerEventData.InputButton.Left,
                position = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center))
            };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer, hits);
            Assert.That(hits, Is.Not.Empty, $"No UI under pointer at {name}.");
            var hit = hits[0].gameObject;
            Assert.That(hit.GetComponentInParent<Button>(), Is.EqualTo(button), $"The pointer over {name} hit {hit.name}.");
            pointer.pointerCurrentRaycast = hits[0];
            ExecuteEvents.ExecuteHierarchy(hit, pointer, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.ExecuteHierarchy(hit, pointer, ExecuteEvents.pointerUpHandler);
            ExecuteEvents.ExecuteHierarchy(hit, pointer, ExecuteEvents.pointerClickHandler);
        }
    }
}
