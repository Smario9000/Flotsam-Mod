using System;

namespace FlotsamMod
{
    // WorldMapTownheartPhycis2D drives a map-only body. Its GameObject sleeps
    // in town. Keep velocity here instead of waking the map camera and UI.
    internal sealed class Helm
    {
        internal float X, Z, Yaw;
        internal bool Moving => X != 0 || Z != 0 || Yaw != 0;
        private float remaining, duration, startX, startZ;
        internal void Stop() { CoastPanel.Remaining = remaining = X = Z = Yaw = 0; }

        // Integrate a quadratic falloff. A key release captures the starting
        // velocity once, so changing F9 mid-coast cannot extend the current glide.
        private void Coast(float dt, out float dx, out float dz)
        {
            if (remaining <= 0)
            {
                remaining = duration = CoastPanel.Seconds;
                startX = X;
                startZ = Z;
            }
            float a = remaining / duration;
            remaining = Math.Max(0, remaining - dt);
            if (remaining < .00001f) remaining = 0;
            float b = remaining / duration;
            float integral = duration * (a*a*a - b*b*b) / 3f;
            dx = startX * integral;
            dz = startZ * integral;
            X = startX*b*b;
            Z = startZ*b*b;
        }

        // Integrate the response over the whole frame. Returning the integral
        // instead of the final velocity * dt keeps short taps consistent at 30/60/120 Hz.
        private static float Advance(ref float velocity, float target, float rate, float dt)
        {
            float old = velocity;
            velocity = target + (old-target)*(float)Math.Exp(-rate*dt);
            float travel = target*dt + (old-velocity)/rate;
            if (target == 0 && Math.Abs(velocity)<.04f) velocity = 0;
            return travel;
        }

        internal void Tick(string mode, float dt, float scale, float fixedTime, float maxSpeed, float mass,
            float drag, float angularDrag, float thrust, float turn, float fx, float fz,
            out float dx, out float dz, out float angle)
        {
            // GameSpeedManager scales fixedDeltaTime with timeScale. MoveTo
            // uses unscaled time, Velocity uses scaled time. Force divides
            // thrust by FixedScaledDeltaTime and torque by max(timeScale,1).
            bool force = mode == "Force";
            float step = Math.Max(.033f, fixedTime);
            float speed = mode == "MoveTo" ? thrust : thrust*scale;
            float spin = mode == "MoveTo" ? turn : turn*scale;
            float response = 5f, steering = 8f;
            if (force && mass > 0 && drag > 0)
            {
                speed /= mass*drag*step;
                response = (float)Math.Log(1+drag*step)*scale/step;
            }
            if (force && angularDrag > 0)
            {
                spin /= angularDrag*Math.Max(1,scale);
                steering = (float)Math.Log(1+angularDrag*step)*scale/step;
            }
            // A sleeping Rigidbody2D cannot enforce the project speed limit.
            speed = Math.Max(-maxSpeed*scale,Math.Min(maxSpeed*scale,speed));
            // Ease non-force modes too. They otherwise jump to full speed
            // immediately. No extra cruise-speed multiplier for fast-forward.
            if (thrust == 0 && (X != 0 || Z != 0)) Coast(dt, out dx, out dz);
            else
            {
                remaining = 0;
                dx = Advance(ref X, speed*fx, response, dt);
                dz = Advance(ref Z, speed*fz, response, dt);
            }
            CoastPanel.Remaining = remaining;
            angle = Advance(ref Yaw, spin, steering, dt);
        }
    }
}
