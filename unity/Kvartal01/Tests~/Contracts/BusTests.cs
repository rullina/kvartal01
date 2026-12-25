using System;
using System.Collections.Generic;
using Kvartal.Contracts;
using Xunit;

namespace Kvartal.Contracts.Tests
{
    public class BusTests
    {
        [Fact]
        public void HandlersRunInSubscriptionOrder()
        {
            var bus = new EventBus();
            var log = new List<string>();
            bus.Subscribe<WeaponChanged>(e => log.Add("a:" + e.Id));
            bus.Subscribe<WeaponChanged>(e => log.Add("b:" + e.Id));
            bus.Publish(new WeaponChanged("rifle"));
            Assert.Equal(new[] { "a:rifle", "b:rifle" }, log);
        }

        [Fact]
        public void OtherEventTypesAreNotDelivered()
        {
            var bus = new EventBus();
            int n = 0;
            bus.Subscribe<PlayerDowned>(_ => n++);
            bus.Publish(new PanicStarted());
            Assert.Equal(0, n);
            bus.Publish(new PlayerDowned());
            Assert.Equal(1, n);
        }

        [Fact]
        public void DisposeUnsubscribes()
        {
            var bus = new EventBus();
            int n = 0;
            var sub = bus.Subscribe<PlayerDowned>(_ => n++);
            bus.Publish(new PlayerDowned());
            sub.Dispose();
            sub.Dispose();                                   // unsubscribing twice is harmless
            bus.Publish(new PlayerDowned());
            Assert.Equal(1, n);
            Assert.Equal(0, bus.SubscriberCount<PlayerDowned>());
        }

        [Fact]
        public void SubscribeDuringPublishTakesEffectNextTime()
        {
            var bus = new EventBus();
            int late = 0;
            bus.Subscribe<PlayerDowned>(_ => bus.Subscribe<PlayerDowned>(__ => late++));
            bus.Publish(new PlayerDowned());
            Assert.Equal(0, late);
            bus.Publish(new PlayerDowned());
            Assert.Equal(1, late);
        }

        [Fact]
        public void UnsubscribeDuringPublishDoesNotSkipOthers()
        {
            var bus = new EventBus();
            var log = new List<int>();
            IDisposable first = null;
            first = bus.Subscribe<PlayerDowned>(_ => { log.Add(1); first.Dispose(); });
            bus.Subscribe<PlayerDowned>(_ => log.Add(2));
            bus.Publish(new PlayerDowned());
            bus.Publish(new PlayerDowned());
            Assert.Equal(new[] { 1, 2, 2 }, log);
        }

        [Fact]
        public void FailingHandlerDoesNotStopOthers()
        {
            var bus = new EventBus();
            int n = 0;
            bus.Subscribe<PlayerDowned>(_ => throw new InvalidOperationException("boom"));
            bus.Subscribe<PlayerDowned>(_ => n++);
            var ex = Assert.Throws<AggregateException>(() => bus.Publish(new PlayerDowned()));
            Assert.Single(ex.InnerExceptions);
            Assert.Equal(1, n);
        }

        [Fact]
        public void GameEventsResetGivesCleanBus()
        {
            int n = 0;
            GameEvents.Subscribe<PlayerDowned>(_ => n++);
            GameEvents.Publish(new PlayerDowned());
            GameEvents.Reset();
            GameEvents.Publish(new PlayerDowned());
            Assert.Equal(1, n);
        }
    }
}
