using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Fomoxa.Unity.Rapier.Tests
{
    public sealed class RapierIconTest
    {
        [Test]
        public void RapierPhysicsCarriesTheFomoxaIconOfTheMainPackage()
        {
            Assert.AreEqual(FomoxaIcon.Path, typeof(RapierPhysics).GetCustomAttribute<IconAttribute>(false)?.path);
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<Texture2D>(FomoxaIcon.Path));
            Assert.AreEqual(EditorGUIUtility.isProSkin ? "d_FomoxaIcon" : "FomoxaIcon", AssetPreview.GetMiniTypeThumbnail(typeof(RapierPhysics))?.name);
        }
    }
}
