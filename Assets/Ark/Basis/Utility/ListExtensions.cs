using System;
using System.Collections.Generic;

namespace Ark
{
    /// <summary>
    /// リストの拡張メソッド
    /// </summary>
    public static class ListExtensions
    {
        /// <summary>
        /// 並びをかき混ぜます。同じシードと同じ要素数なら、いつも同じ混ざり方になります
        /// </summary>
        public static void Shuffle<T>(this IList<T> items, int seed)
        {
            var random = new Random(seed);

            for (var i = items.Count - 1; i > 0; i--)
            {
                var other = random.Next(i + 1);
                (items[i], items[other]) = (items[other], items[i]);
            }
        }
    }
}
