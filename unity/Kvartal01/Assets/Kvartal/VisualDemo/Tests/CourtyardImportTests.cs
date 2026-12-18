using Kvartal.VisualDemo.Editor;
using NUnit.Framework;

namespace Kvartal.VisualDemo.Tests
{
    public class CourtyardImportTests
    {
        [Test]
        public void SceneResolvesMeshesAndLitTexturesAfterImport()
        {
            DemoBuild.CheckImport();
        }
    }
}
