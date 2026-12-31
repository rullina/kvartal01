using Kvartal.Contracts;
using NUnit.Framework;
using UnityEngine;

namespace Kvartal.AdapterCheck
{
    public class ReplayWindowTests
    {
        [Test, NonParallelizable]
        public void OrdinaryWindowTracksFocusWithoutAReplay()
        {
            bool previous = Application.isFocused;
            try
            {
                Assert.That(ReplayWindow.Virtual, Is.False);
                Application.isFocused = false;
                Assert.That(ReplayWindow.Focused, Is.False);
                Application.isFocused = true;
                Assert.That(ReplayWindow.Focused, Is.True);
            }
            finally
            {
                Application.isFocused = previous;
            }
        }
    }
}
