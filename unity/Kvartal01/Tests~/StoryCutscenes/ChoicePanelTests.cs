using Xunit;

namespace Kvartal.Story.Cutscenes.Tests
{
    public class ChoicePanelTests
    {
        [Fact]
        public void Default_mode_preserves_exact_godot_wording()
        {
            var panel = new ChoicePanelState();
            panel.Show(rollcall: false);

            Assert.True(panel.Visible);
            Assert.Equal("YARIK", panel.Title);
            Assert.Equal("KILL THEM ALL", panel.OptionText);
            Assert.False(panel.Checked);
        }

        [Fact]
        public void Rollcall_mode_uses_stadium_incoming_call_wording()
        {
            var panel = new ChoicePanelState();
            panel.Show(rollcall: true);

            Assert.True(panel.Visible);
            Assert.Equal("STADIUM   /   INCOMING", panel.Title);
            Assert.Equal("TAKE THE CALL", panel.OptionText);
        }

        [Fact]
        public void Confirm_key_waits_028s_then_emits_confirmed_and_closes()
        {
            var panel = new ChoicePanelState();
            int confirmed = 0;
            panel.Confirmed += () => confirmed++;
            panel.Show();

            Assert.True(panel.HandleConfirmKey(pressed: true, echo: false));
            Assert.True(panel.Checked);
            Assert.True(panel.PendingConfirm);
            Assert.Equal(0, confirmed);

            panel.Tick(0.20f);
            Assert.Equal(0, confirmed);
            Assert.True(panel.Visible);

            panel.Tick(0.08f);
            Assert.Equal(1, confirmed);
            Assert.False(panel.Visible);
            Assert.True(panel.Closed);
        }

        [Fact]
        public void Echo_and_hidden_keys_are_ignored()
        {
            var panel = new ChoicePanelState();
            Assert.False(panel.HandleConfirmKey(pressed: true, echo: false));

            panel.Show();
            Assert.False(panel.HandleConfirmKey(pressed: true, echo: true));
            Assert.False(panel.HandleConfirmKey(pressed: false, echo: false));
            Assert.False(panel.Checked);
        }

        [Fact]
        public void Double_confirm_fires_event_once()
        {
            var panel = new ChoicePanelState();
            int confirmed = 0;
            panel.Confirmed += () => confirmed++;
            panel.Show();

            panel.SetChecked(true);
            panel.Tick(0.15f);
            panel.SetChecked(true);
            panel.Tick(0.15f);
            panel.Tick(0.50f);

            Assert.Equal(1, confirmed);
        }

        [Fact]
        public void Pause_zero_dt_freezes_confirm_timer_like_godot_create_timer_false()
        {
            var panel = new ChoicePanelState();
            int confirmed = 0;
            panel.Confirmed += () => confirmed++;
            panel.Show();
            panel.SetChecked(true);

            panel.Tick(0f);
            panel.Tick(0f);
            Assert.Equal(0, confirmed);
            Assert.Equal(0f, panel.ConfirmTimer);
        }
    }
}
