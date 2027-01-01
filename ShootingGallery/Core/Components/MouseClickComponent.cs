using System;
using CoreEssentials.GameSystems.EntitySystems.EntityOOPSystem.Components;
using CoreEssentials.Inputs;
using Microsoft.Xna.Framework;

namespace ShootingGallery.Core
{
    /// <summary>
    /// Raises <see cref="Clicked"/> on the left-mouse-button press edge, with the click
    /// position in screen space. Rides on CE's Input system (updated by MainGame each frame),
    /// so no per-frame MouseState polling is needed here.
    /// </summary>
    public class MouseClickComponent : EntityComponent
    {
        public event Action<Vector2> Clicked;

        private bool _subscribed;

        private void OnMouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButton.Left)
                return;

            // Convert window pixels to logical coordinates so hit-testing against
            // entity positions works on all platforms (WebGL reports device pixels).
            var position = e.Position;
            if (Game != null && Input.TryWindowToLogical(position, Game, out var logicalPosition))
            {
                position = logicalPosition;
            }

            Clicked?.Invoke(position);
        }

        public override void OnAttach()
        {
            base.OnAttach();
            // Guard against duplicate OnAttach calls on the same instance (observed in the
            // running build): each extra subscription would fire one click N times.
            if (_subscribed)
                return;
            _subscribed = true;
            Input.Mouse.MouseDown += OnMouseDown;
        }

        public override void OnDetach()
        {
            if (_subscribed)
            {
                _subscribed = false;
                Input.Mouse.MouseDown -= OnMouseDown;
            }
            base.OnDetach();
        }
    }
}
