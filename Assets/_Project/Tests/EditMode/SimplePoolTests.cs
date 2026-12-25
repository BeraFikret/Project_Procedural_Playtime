using System;
using System.Collections.Generic;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Pooling;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    public class SimplePoolTests
    {
        [Test]
        public void BoskenUretir_SonraAyniOrnegiVerir()
        {
            SimplePool<object> pool = CreatePool(10);
            object first = pool.Get();
            object second = pool.Get();
            Assert.AreNotSame(first, second);

            pool.Release(first);
            Assert.AreSame(first, pool.Get());

            AssertCounters(pool, created: 2, reused: 1, destroyed: 0, active: 2, inactive: 0);
        }

        [Test]
        public void SinirAsilinca_FazlasiYokEdilir()
        {
            var destroyed = new List<object>();
            var pool = new SimplePool<object>(() => new object(), null, null, destroyed.Add, 1);
            object first = pool.Get();
            object second = pool.Get();

            pool.Release(first);
            Assert.IsEmpty(destroyed);
            pool.Release(second);

            CollectionAssert.AreEqual(new[] { second }, destroyed);
            AssertCounters(pool, created: 2, reused: 0, destroyed: 1, active: 0, inactive: 1);
            Assert.AreSame(first, pool.Get());
        }

        [Test]
        public void EnCokKullanimiTutan_Havuz_IkinciTurdaUretmez()
        {
            var pool = new SimplePool<object>(() => new object(), null, null, null, 1, retainsPeak: true);
            var items = new List<object>();
            for (int i = 0; i < 5; i++) items.Add(pool.Get());
            foreach (object item in items) pool.Release(item);
            Assert.AreEqual(5, pool.PeakActive);
            AssertCounters(pool, created: 5, reused: 0, destroyed: 0, active: 0, inactive: 5);

            items.Clear();
            for (int i = 0; i < 5; i++) items.Add(pool.Get());
            AssertCounters(pool, created: 5, reused: 5, destroyed: 0, active: 5, inactive: 0);
        }

        [Test]
        public void SifirKapasite_HepsiniYokEder()
        {
            SimplePool<object> pool = CreatePool(0);
            pool.Release(pool.Get());
            AssertCounters(pool, created: 1, reused: 0, destroyed: 1, active: 0, inactive: 0);
        }

        [Test]
        public void CiftVeYabanciRelease_IstisnaFirlatir()
        {
            SimplePool<object> pool = CreatePool(10);
            object item = pool.Get();
            pool.Release(item);

            Assert.Throws<InvalidOperationException>(() => pool.Release(item));
            Assert.Throws<InvalidOperationException>(() => pool.Release(new object()));
            Assert.Throws<ArgumentNullException>(() => pool.Release(null));
            AssertCounters(pool, created: 1, reused: 0, destroyed: 0, active: 0, inactive: 1);
        }

        [Test]
        public void GeriCagrilar_DogruSiradaCalisir()
        {
            var log = new List<string>();
            var pool = new SimplePool<object>(
                () => { log.Add("create"); return new object(); },
                _ => log.Add("get"),
                _ => log.Add("release"),
                _ => log.Add("destroy"),
                0);

            pool.Release(pool.Get());

            CollectionAssert.AreEqual(new[] { "create", "get", "release", "destroy" }, log);
        }

        [Test]
        public void GecersizArgumanlar_IstisnaFirlatir()
        {
            Assert.Throws<ArgumentNullException>(() => new SimplePool<object>(null, null, null, null, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => CreatePool(-1));
        }

        private static SimplePool<object> CreatePool(int maxRetained) =>
            new SimplePool<object>(() => new object(), null, null, null, maxRetained);

        private static void AssertCounters(
            SimplePool<object> pool, int created, int reused, int destroyed, int active, int inactive)
        {
            Assert.AreEqual(created, pool.Created);
            Assert.AreEqual(reused, pool.Reused);
            Assert.AreEqual(destroyed, pool.Destroyed);
            Assert.AreEqual(active, pool.ActiveCount);
            Assert.AreEqual(inactive, pool.InactiveCount);
        }
    }
}
