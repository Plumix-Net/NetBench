using Plumix.Rendering;
using Rect = Plumix.UI.Rect;

namespace NetBench;

/// <summary>Положение узла семантики на экране. Файл общий для NetBench.Mobile.Tests и NetBench.Screenshots.</summary>
internal static class SemanticsNodeExtensions
{
    extension(SemanticsNode node)
    {
        /// <summary>
        /// <see cref="SemanticsNode.Rect"/> в координатах корня: как и во Flutter, узел знает только преобразование
        /// к родителю.
        /// </summary>
        public Rect GlobalRect
        {
            get
            {
                var rect = node.Rect;
                for (var current = node; current is not null; current = current.Parent)
                {
                    if (current.Transform is { } transform)
                    {
                        rect = MatrixUtils.TransformRect(transform, rect);
                    }
                }

                return rect;
            }
        }
    }
}
