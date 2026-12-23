using UnityEngine;

namespace Ark.Character
{
    /// <summary>
    /// 壁で止まり、段差と坂を上り下りする、人の形の移動。CharacterController の代わり。
    /// CharacterController は足元のメッシュの三角形を毎回すべて集めるため、細かいメッシュの上では重い。
    /// ここでは、体のカプセルを段差の分だけ床から浮かせて横へ動かし、高さは足元へ落とした球1つで決める
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CapsuleCollider), typeof(Rigidbody))]
    public class CharacterMover : MonoBehaviour
    {
        /// <summary>調べるカプセルを、当たり判定よりこれだけ(m)細くする。触れている壁も見つけられるように</summary>
        private const float Gap = 0.01f;

        /// <summary>1回の移動で、壁に沿って向きを変える回数</summary>
        private const int MaxSlides = 4;

        /// <summary>落ちているとき、足がこの高さ(m)まで床にめり込んでいたら、床の上へ戻す</summary>
        private const float LandingLift = 0.1f;

        /// <summary>面の向きの上向きの成分がこれより小さい(約78度より急な)所には、立てずにすべり落ちる</summary>
        private const float StandableY = 0.2f;

        [Tooltip("これより急な坂(度)は、歩いて上れない。上に落ちたときは、その場に立てる")]
        [Range(0f, 89f)] [SerializeField] private float slopeLimit = 50f;

        [Tooltip("この高さ(m)までの段差は、そのまま上がる")]
        [Min(0f)] [SerializeField] private float stepOffset = 0.4f;

        [Tooltip("立っているとき、カプセルの底を床からこれだけ(m)浮かせる")]
        [Min(0f)] [SerializeField] private float groundGap = 0.08f;

        [Tooltip("ぶつかるレイヤー")]
        [SerializeField] private LayerMask solid = Physics.DefaultRaycastLayers;

        [Header("Push")]
        [Tooltip("物を押す力(N)")]
        [Min(0f)] [SerializeField] private float pushForce = 600f;

        [Tooltip("物を押して動かす速さの上限(m/秒)")]
        [Min(0f)] [SerializeField] private float pushSpeed = 3f;

        [Tooltip("これより重い物(kg)は押せない")]
        [Min(0f)] [SerializeField] private float heaviestPush = 150f;

        /// <summary>地面に立っているか。最後の Move の結果</summary>
        public bool IsGrounded { get; private set; }

        /// <summary>立っている床。空中なら null</summary>
        public Collider Ground { get; private set; }

        /// <summary>最後の Move で実際に動いた速さ(m/秒)</summary>
        public Vector3 Velocity { get; private set; }

        /// <summary>体の当たり判定</summary>
        public CapsuleCollider Capsule
        {
            get
            {
                if (_Capsule == null)
                {
                    _Capsule = GetComponent<CapsuleCollider>();
                }
                return _Capsule;
            }
        }

        private CapsuleCollider _Capsule;
        // 押している物
        private Collider _Pushed;      // この Move で押している、足元の低い物。床や段差として数えない
        private float _PushStep = -1f; // 最後に押した物理の1コマ
        private float _PushTime = -1f; // 最後に押した時刻
        private float _StuckTime;      // 押しても動かない時間(秒)

        private readonly RaycastHit[] _Hits = new RaycastHit[32];
        private readonly Collider[] _Overlaps = new Collider[16];

        // 体の形。どれも transform.position から
        private float _Radius;
        private Vector3 _Low;
        private Vector3 _High;
        private float _StepLift;
        private float _WalkableY;

        private void Reset()
        {
            SetUpBody();
        }

        private void Awake()
        {
            SetUpBody();
        }

        private void SetUpBody()
        {
            // 位置は Move が決める。ほかの物からは、動く壁として見える
            Rigidbody body = GetComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            body.interpolation = RigidbodyInterpolation.None;
            Capsule.excludeLayers = ~solid;
        }

        /// <summary>歩いた扱いにせず、その場所へ移す。空中にいる扱いから始まる</summary>
        public void Teleport(Vector3 position)
        {
            transform.position = position;
            IsGrounded = false;
            Ground = null;
            Velocity = Vector3.zero;
        }

        /// <summary>motion(m)だけ動く。ぶつかったら、そこで止まるか壁に沿って動く。返すのは、ぶつかった向き</summary>
        public CollisionFlags Move(Vector3 motion)
        {
            ReadShape();
            Vector3 start = transform.position;
            Vector3 position = start;
            Vector3 side = new Vector3(motion.x, 0f, motion.z);
            CollisionFlags flags = CollisionFlags.None;

            // 床に沿って歩くのは、前の Move で立っていて、跳び上がらないとき
            bool walking = IsGrounded && motion.y <= 0f;
            PushOut(ref position, walking ? _StepLift : 0f);

            IsGrounded = false;
            Ground = null;
            if (walking)
            {
                Walk(ref position, side, -motion.y, ref flags);
            }
            else
            {
                Glide(ref position, side, ref flags);
                if (motion.y > 0f)
                {
                    Rise(ref position, motion.y, ref flags);
                }
                else
                {
                    Fall(ref position, -motion.y, ref flags);
                }
            }

            _Pushed = null;
            transform.position = position;
            Velocity = Time.deltaTime > 0f ? (position - start) / Time.deltaTime : Vector3.zero;
            return flags;
        }

        private void ReadShape()
        {
            CapsuleCollider capsule = Capsule;
            float half = Mathf.Max(0f, capsule.height * 0.5f - capsule.radius);
            _Radius = capsule.radius - Gap;
            _Low = capsule.center + Vector3.down * half;
            _High = capsule.center + Vector3.up * half;
            // 浮かせたカプセルの底が、床から stepOffset の高さになるように
            _StepLift = Mathf.Clamp(stepOffset - groundGap, 0f, half * 2f);
            _WalkableY = Mathf.Cos(slopeLimit * Mathf.Deg2Rad);
        }

        // ---- 歩く ----

        /// <summary>床に沿って歩く。段差は上り、上れない坂と段差は壁として扱う</summary>
        private void Walk(ref Vector3 position, Vector3 side, float drop, ref CollisionFlags flags)
        {
            Vector3 first = side;
            side = PushLow(position, side, ref flags);

            // 下り坂で浮かないよう、坂の限界の分までは床を追いかける。それより低い所へは落ちる
            float reach = Mathf.Max(drop, first.magnitude * Mathf.Tan(slopeLimit * Mathf.Deg2Rad) + 0.02f);

            // いまの position の床。床を調べるのが一番重いので、動いた先で調べた結果を使い回す
            bool known = false;
            bool found = false;
            RaycastHit ground = default;
            float change = 0f;

            for (int i = 0; i < MaxSlides && side.sqrMagnitude > 1e-10f; i++)
            {
                float length = side.magnitude;
                Vector3 direction = side / length;
                bool blocked = CastBody(position, _StepLift, direction, length, out RaycastHit wall);
                float travel = blocked ? Travel(wall, direction, length) : length;
                Vector3 next = position + direction * travel;

                // 動いた先の床が高すぎたり急すぎたりしないか
                found = FindGround(next, _StepLift, reach, out ground, out change);
                known = true;
                if (found && change > 0.001f)
                {
                    if (CanClimb(ground, position.y, next, change, out Vector3 aside))
                    {
                        next += aside;
                        next.y += change;
                        change = 0f;
                        known = aside == Vector3.zero;
                    }
                    else if (CastFeet(position, direction, travel, out RaycastHit edge))
                    {
                        // 上がれないので、足が当たる所で止まる
                        travel = Travel(edge, direction, travel);
                        next = position + direction * travel;
                        wall = edge;
                        blocked = true;
                        known = false;
                    }
                    else
                    {
                        // 足が当たらないなら、坂のすそに沿って歩いているだけ。高さは変えない
                        change = 0f;
                    }
                }

                position = next;
                if (!blocked)
                {
                    break;
                }
                Push(wall, direction, length);
                flags |= CollisionFlags.Sides;
                side = SlideAlongWall(direction * (length - travel), wall.normal, first);
            }

            if (!known)
            {
                found = FindGround(position, _StepLift, reach, out ground, out change);
                if (found && change > 0.001f)
                {
                    if (CanClimb(ground, position.y, position, change, out Vector3 aside))
                    {
                        position += aside;
                    }
                    else
                    {
                        change = 0f;
                    }
                }
            }
            if (found && Walkable(ground))
            {
                position.y += change;
                Land(ground, ref flags);
                return;
            }
            Fall(ref position, drop, ref flags);
        }

        /// <summary>その床へ上がれるか。rise は体が上がる高さ、aside は頭が何かの縁をよけるために横へずれる分</summary>
        private bool CanClimb(RaycastHit floor, float feet, Vector3 next, float rise, out Vector3 aside)
        {
            aside = Vector3.zero;
            if (!Walkable(floor, out float top) || top > feet - groundGap + stepOffset + Gap)
            {
                return false;
            }
            // 頭の上に空きがあるか
            Vector3 head = next + _High;
            if (!Cast(head, head, Vector3.up, rise + Gap, out RaycastHit above))
            {
                return true;
            }

            // 張り出した物の下の縁などに頭の横がかすっているだけなら、その分だけ横へよける(坂を上りながら縁に沿って歩けるように)
            const float MaxAside = 0.1f;
            Vector3 outward = new Vector3(above.normal.x, 0f, above.normal.z);
            float flat = outward.magnitude;
            if (above.normal.y >= 0f || flat < 0.2f)
            {
                return false;
            }
            float shift = (rise + Gap - above.distance) * -above.normal.y / flat + 0.001f;
            outward /= flat;
            if (shift > MaxAside || CastBody(next, _StepLift, outward, shift, out _))
            {
                return false;
            }
            aside = outward * shift;
            return !Cast(head + aside, head + aside, Vector3.up, rise + Gap, out _);
        }

        // ---- 押す ----

        /// <summary>
        /// 足元の低い物(丸太など)は、段差として上がらずに押す。押しても動かないときだけ、段差として上がれるようにする。
        /// 返すのは、その物の手前で止まるように短くした動き
        /// </summary>
        private Vector3 PushLow(Vector3 position, Vector3 side, ref CollisionFlags flags)
        {
            const float GiveUp = 0.4f;
            float length = side.magnitude;
            if (length < 1e-5f)
            {
                return side;
            }
            Vector3 direction = side / length;
            if (!FindPushable(position, direction, length, out RaycastHit hit)
                || !Push(hit, direction, length) || _StuckTime > GiveUp)
            {
                return side;
            }
            _Pushed = hit.collider;
            flags |= CollisionFlags.Sides;
            float travel = Travel(hit, direction, length);
            return direction * travel + SlideAlongWall(direction * (length - travel), hit.normal, side);
        }

        /// <summary>足元の行く手にある、押せる物を探す。床として乗ってしまう前に見つかるよう、低い所を少し先まで調べる</summary>
        private bool FindPushable(Vector3 position, Vector3 direction, float length, out RaycastHit nearest)
        {
            const float Ahead = 0.05f;
            Vector3 feet = position + _Low + Vector3.down * groundGap;
            int count = Physics.SphereCastNonAlloc(feet, _Radius, direction, _Hits, length + Ahead, solid, QueryTriggerInteraction.Ignore);
            nearest = default;
            bool found = false;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = _Hits[i];
                if (!Pushable(hit.rigidbody) || IsSelf(hit.collider) || (found && hit.distance >= nearest.distance))
                {
                    continue;
                }
                Vector3 center = hit.rigidbody.worldCenterOfMass;
                if (position.y > center.y)
                {
                    continue; // 上に乗っている
                }
                if (hit.distance <= 0f)
                {
                    // もう触れている。離れていく向きなら押さない
                    hit.point = hit.collider.ClosestPoint(feet);
                    if (Vector3.Dot(hit.point - feet, direction) <= 0f)
                    {
                        continue;
                    }
                }
                nearest = hit;
                found = true;
            }
            return found;
        }

        private bool Pushable(Rigidbody body)
        {
            return body != null && !body.isKinematic && body.mass <= heaviestPush;
        }

        /// <summary>当たった物が押せる物なら、direction の向きへ押す。length はこの Move で進みたかった距離</summary>
        private bool Push(RaycastHit hit, Vector3 direction, float length)
        {
            Rigidbody body = hit.rigidbody;
            if (!Pushable(body) || Time.deltaTime <= 0f)
            {
                return false;
            }
            // 低い丸い物は上の方に当たる。そこを押すと空回りするので、重心の高さで押す
            var point = new Vector3(hit.point.x, body.worldCenterOfMass.y, hit.point.z);
            float speed = Vector3.Dot(body.GetPointVelocity(point), direction);
            if (Time.time - _PushTime > 0.25f || speed > 0.2f)
            {
                _StuckTime = 0f;
            }
            else if (Time.time > _PushTime)
            {
                _StuckTime += Time.deltaTime;
            }
            _PushTime = Time.time;

            // 物理は決まった間隔で進むので、1回進むまでに何度も押さない
            if (_PushStep != Time.fixedTime)
            {
                _PushStep = Time.fixedTime;
                float lacking = Mathf.Min(length / Time.deltaTime, pushSpeed) - speed;
                if (lacking > 0f)
                {
                    body.AddForceAtPosition(direction * Mathf.Min(body.mass * lacking, pushForce * Time.fixedDeltaTime), point, ForceMode.Impulse);
                }
            }
            return true;
        }

        // ---- 空中 ----

        /// <summary>空中で横へ動く</summary>
        private void Glide(ref Vector3 position, Vector3 side, ref CollisionFlags flags)
        {
            Vector3 first = side;
            for (int i = 0; i < MaxSlides && side.sqrMagnitude > 1e-10f; i++)
            {
                float length = side.magnitude;
                Vector3 direction = side / length;
                if (!CastBody(position, 0f, direction, length, out RaycastHit hit))
                {
                    position += side;
                    return;
                }
                float travel = Travel(hit, direction, length);
                position += direction * travel;
                flags |= CollisionFlags.Sides;
                Push(hit, direction, length);

                Vector3 rest = direction * (length - travel);
                side = hit.normal.y >= _WalkableY
                    ? Vector3.ProjectOnPlane(rest, hit.normal) // 歩ける坂には、そのまま乗り上げる
                    : SlideAlongWall(rest, hit.normal, first);
            }
        }

        private void Rise(ref Vector3 position, float height, ref CollisionFlags flags)
        {
            if (Cast(position + _High, position + _High, Vector3.up, height + Gap, out RaycastHit ceiling))
            {
                height = Mathf.Clamp(ceiling.distance - Gap, 0f, height);
                flags |= CollisionFlags.Above;
            }
            position.y += height;
        }

        private void Fall(ref Vector3 position, float drop, ref CollisionFlags flags)
        {
            if (!FindGround(position, LandingLift, drop, out RaycastHit ground, out float change))
            {
                position.y -= drop;
                return;
            }
            if (Walkable(ground))
            {
                position.y += change;
                Land(ground, ref flags);
                return;
            }
            if (ground.normal.y >= StandableY)
            {
                // 歩いて上れない坂でも、落ちてきたら立てる。めり込みは直さず、坂を押し上げられないようにする
                position.y += Mathf.Min(change, 0f);
                Land(ground, ref flags);
                return;
            }

            // 壁のような面。触れる所まで落ちて、残りは坂に沿ってすべる
            float before = position.y;
            change = Mathf.Min(change, 0f);
            position.y += change;
            Vector3 slide = Vector3.ProjectOnPlane(Vector3.down * (drop + change), ground.normal);
            float length = slide.magnitude;
            if (length > 1e-5f)
            {
                Vector3 direction = slide / length;
                if (CastBody(position, 0f, direction, length, out RaycastHit hit))
                {
                    length = Travel(hit, direction, length);
                }
                position += direction * length;
            }

            // 壁どうしの間などにはまって、もう落ちられない。立っている扱いにして、跳んで出られるようにする
            if (before - position.y < drop * 0.2f)
            {
                Land(ground, ref flags);
            }
        }

        private void Land(RaycastHit ground, ref CollisionFlags flags)
        {
            IsGrounded = true;
            Ground = ground.collider;
            flags |= CollisionFlags.Below;
        }

        // ---- 形を調べる ----

        /// <summary>
        /// 足元の球を落として床を探す。lift: 始める高さ(体の中なので、必ず空いている)、reach: いまより低い所を探す深さ。
        /// change は、その床に立つために上がる(負なら下がる)高さ
        /// </summary>
        private bool FindGround(Vector3 position, float lift, float reach, out RaycastHit ground, out float change)
        {
            Vector3 from = position + _Low + Vector3.up * lift;
            float rest = lift + groundGap + Gap;
            bool found = Cast(from, from, Vector3.down, rest + reach, out ground);
            change = found ? rest - ground.distance : 0f;
            return found;
        }

        private bool Walkable(RaycastHit ground)
        {
            return Walkable(ground, out _);
        }

        /// <summary>立てる床か。top は床の高さ。段の角に触れたときは、角の上の面で決める</summary>
        private bool Walkable(RaycastHit ground, out float top)
        {
            top = ground.point.y;
            if (ground.normal.y >= _WalkableY)
            {
                return true;
            }
            const float Above = 0.1f;
            Vector3 inward = new Vector3(-ground.normal.x, 0f, -ground.normal.z).normalized * 0.02f;
            var down = new Ray(ground.point + inward + Vector3.up * Above, Vector3.down);
            if (ground.collider.Raycast(down, out RaycastHit face, Above * 2f) && face.normal.y >= _WalkableY)
            {
                top = Mathf.Max(top, face.point.y);
                return true;
            }
            return false;
        }

        private bool CastBody(Vector3 position, float lift, Vector3 direction, float distance, out RaycastHit nearest)
        {
            return Cast(position + _Low + Vector3.up * lift, position + _High, direction, distance + Gap * 2f, out nearest);
        }

        private bool CastFeet(Vector3 position, Vector3 direction, float distance, out RaycastHit nearest)
        {
            Vector3 feet = position + _Low;
            return Cast(feet, feet, direction, distance + Gap * 2f, out nearest);
        }

        /// <summary>ぶつかる手前で止まるまでの距離。面から Gap だけ離しておく</summary>
        private static float Travel(RaycastHit hit, Vector3 direction, float length)
        {
            float facing = Mathf.Max(0.2f, -Vector3.Dot(direction, hit.normal));
            return Mathf.Clamp(hit.distance - Gap / facing, 0f, length);
        }

        /// <summary>壁に沿う向きに直す。はじめに進みたかった向きより後ろへは戻らない(角で震えないように)</summary>
        private static Vector3 SlideAlongWall(Vector3 rest, Vector3 normal, Vector3 first)
        {
            Vector3 wall = new Vector3(normal.x, 0f, normal.z);
            if (wall.sqrMagnitude < 1e-6f)
            {
                return Vector3.zero;
            }
            Vector3 slide = Vector3.ProjectOnPlane(rest, wall.normalized);
            slide.y = 0f;
            return Vector3.Dot(slide, first) > 0f ? slide : Vector3.zero;
        }

        /// <summary>カプセル(low と high が同じなら球)を動かして、最初にぶつかる物を探す。自分は数えない</summary>
        private bool Cast(Vector3 low, Vector3 high, Vector3 direction, float distance, out RaycastHit nearest)
        {
            int count = low == high
                ? Physics.SphereCastNonAlloc(low, _Radius, direction, _Hits, distance, solid, QueryTriggerInteraction.Ignore)
                : Physics.CapsuleCastNonAlloc(low, high, _Radius, direction, _Hits, distance, solid, QueryTriggerInteraction.Ignore);
            nearest = default;
            bool found = false;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = _Hits[i];
                // 距離 0 は、始めから重なっている物。向きが分からないので PushOut に任せる
                if (hit.distance <= 0f || (found && hit.distance >= nearest.distance) || hit.collider == _Pushed || IsSelf(hit.collider))
                {
                    continue;
                }
                nearest = hit;
                found = true;
            }
            return found;
        }

        /// <summary>動いてきた乗り物などが体に重なっていたら、外へ押し出す</summary>
        private void PushOut(ref Vector3 position, float lift)
        {
            for (int pass = 0; pass < 3; pass++)
            {
                int count = Physics.OverlapCapsuleNonAlloc(position + _Low + Vector3.up * lift, position + _High, _Radius,
                    _Overlaps, solid, QueryTriggerInteraction.Ignore);
                bool moved = false;
                for (int i = 0; i < count; i++)
                {
                    Collider other = _Overlaps[i];
                    if (!IsSelf(other) && Physics.ComputePenetration(Capsule, position, transform.rotation,
                        other, other.transform.position, other.transform.rotation, out Vector3 direction, out float depth))
                    {
                        position += direction * depth;
                        moved = true;
                    }
                }
                if (!moved)
                {
                    return;
                }
            }
        }

        private bool IsSelf(Collider other)
        {
            return other == _Capsule || other.transform.IsChildOf(transform);
        }
    }
}
