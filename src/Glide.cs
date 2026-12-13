using System;

namespace Nabiz
{
    /// <summary>Bir çizimin doluluğu (0–1) ve iki ölçüm arasındaki yumuşak geçişi. Gerçek değerin ötesine taşmaz.</summary>
    internal struct Glide
    {
        /// <summary>Bundan küçük oynamalarda çizim kıpırdamaz; kesin değer zaten yazıda.</summary>
        private const double Deadband = 0.02;

        private double _from, _to;

        /// <param name="t">Geçişin 0–1 arası ilerlemesi.</param>
        public double At(double t) => t >= 1 ? _to : _from + (_to - _from) * t * t * (3 - 2 * t);

        public void JumpTo(double value) => _from = _to = value;

        /// <param name="t">Önceki geçişin bu andaki ilerlemesi; bitmediyse kaldığı yerden sürer.</param>
        public void Retarget(double to, double t)
        {
            _from = At(t);
            // Boşta ve tam yükte çizim uçta dursun diye %0 ve %100'e her zaman gidilir.
            bool atEnd = to < 0.005 || to > 0.995;
            if (atEnd || Math.Abs(to - _to) > Deadband) _to = to;
        }
    }
}
