namespace Ark
{
    /// <summary>
    /// 実行環境が変わっても同じ値になるハッシュを計算するクラス
    /// </summary>
    /// <remarks>
    /// string.GetHashCodeは実行環境によって値が変わるため、乱数のシードや保存データには使えません。
    /// </remarks>
    public static class StableHash
    {
        /// <summary>
        /// 文字列のハッシュを計算します（FNV-1aを1文字単位で適用したもの）
        /// </summary>
        public static int Compute(string text)
        {
            unchecked
            {
                var hash = 2166136261u;

                foreach (var character in text)
                {
                    hash = (hash ^ character) * 16777619u;
                }

                return (int)hash;
            }
        }
    }
}
