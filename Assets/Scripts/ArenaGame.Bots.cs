using UnityEngine;

public partial class ArenaGame
{
    int BotShotTarget(int slot, Vector3 from)
    {
        int best = -1;
        float lowestCost = float.MaxValue;
        for (int goal = 0; goal < 4; goal++)
        {
            if (goal == slot || !state.present[goal] || state.lives[goal] <= 0) continue;
            var lane = corners[goal] - from;
            float length = lane.magnitude;
            var direction = lane / Mathf.Max(.01f, length);
            float cost = length;
            for (int rival = 0; rival < 4; rival++)
            {
                if (rival == slot || !state.present[rival] || state.lives[rival] <= 0) continue;
                var opponent = Vector3.ProjectOnPlane(avatars[rival].position - from, Vector3.up);
                float along = Vector3.Dot(opponent, direction);
                if (along <= .35f || along > length) continue;
                float clearance = (opponent - direction * along).magnitude;
                cost += 6f * Mathf.Clamp01(1f - clearance / 1.6f);
            }
            if (cost < lowestCost) { lowestCost = cost; best = goal; }
        }
        return best;
    }

    void Bot(int slot)
    {
        var input = inputs[slot];
        var self = Vector3.ProjectOnPlane(avatars[slot].position, Vector3.up);
        var location = Vector3.ProjectOnPlane(ball.position, Vector3.up);
        var flight = Vector3.ProjectOnPlane(BallVelocity, Vector3.up);
        float distance = Vector3.Distance(location, self);
        var intercept = location + flight * Mathf.Clamp(distance / SurfaceSpeed * .5f, 0, .55f);
        intercept.x = Mathf.Clamp(intercept.x, -13f, 13f);
        intercept.z = Mathf.Clamp(intercept.z, -13f, 13f);
        int firstToBall = slot;
        float ownDistance = Vector3.Distance(intercept, self);
        float nearest = ownDistance;
        for (int rival = 0; rival < 4; rival++)
        {
            if (rival != slot && state.present[rival] && state.lives[rival] > 0)
            {
                float rivalDistance = Vector3.Distance(intercept, Vector3.ProjectOnPlane(avatars[rival].position, Vector3.up));
                if (rivalDistance < nearest - .02f || (Mathf.Abs(rivalDistance - nearest) <= .02f && rival > firstToBall))
                {
                    nearest = rivalDistance;
                    firstToBall = rival;
                }
            }
        }

        var goalToPlay = intercept - corners[slot];
        bool defending = goalToPlay.magnitude < 7.5f;
        // Cover the lane back to the goal when beaten to a distant ball. Close
        // opponents can still contest it, including simultaneous foot challenges.
        bool unclaimed = firstToBall == localSlot && distance < 13f && flight.sqrMagnitude < .8f;
        bool challenge = defending || unclaimed || firstToBall == slot || (ownDistance < 3.4f && ownDistance < nearest + 1.25f);
        int goal = BotShotTarget(slot, location);
        if (goal < 0) return;
        var shotDirection = (corners[goal] - location).normalized;
        Vector3 destination;
        if (challenge)
        {
            destination = intercept - shotDirection * .78f;
            var across = self - location;
            if (across.magnitude < 2f && Vector3.Dot(across, shotDirection) > .05f)
            {
                var side = Vector3.Cross(Vector3.up, shotDirection);
                float sign = Vector3.Dot(across, side) >= 0 ? 1f : -1f;
                destination += side * sign * .95f;
            }
        }
        else destination = corners[slot] + goalToPlay.normalized * Mathf.Clamp(goalToPlay.magnitude * .46f, 2f, 8f);

        var travel = destination - self;
        float height = ball.position.y - avatars[slot].position.y;
        var aim = Quaternion.LookRotation(shotDirection.sqrMagnitude > .001f ? shotDirection : avatars[slot].forward);
        var localBall = Quaternion.Inverse(aim) * (ball.position - avatars[slot].position);
        bool inRange = distance < 1.32f && localBall.z > .12f && WithinBootReach(localBall, false);
        float desiredPower = Mathf.Clamp(.24f + Vector3.Distance(location, corners[goal]) * .019f, .3f, .82f);
        if (challenge && distance < 7f && Time.time >= shotCooldown[slot])
            input.shotCharge = Mathf.Min(desiredPower, input.shotCharge + Time.fixedDeltaTime / ChargeSeconds);
        else input.shotCharge = 0;
        input.shot = inRange && input.shotCharge >= Mathf.Min(desiredPower, defending ? .2f : .36f);
        input.power = input.shotCharge;
        if (input.shot) input.shotCharge = 0;
        input.lift = defending ? .13f : .065f;
        input.jump = challenge && distance < 1.15f && height > 1.75f && height < 2.65f && BallVelocity.y < .5f;
        Vector3 facing = (inRange || input.jump) ? shotDirection : travel;
        input.yaw = facing.sqrMagnitude > .01f ? Mathf.Atan2(facing.x, facing.z) * Mathf.Rad2Deg : avatars[slot].eulerAngles.y;
        var relative = Quaternion.Euler(0, -input.yaw, 0) * Vector3.ClampMagnitude(travel * 1.8f, 1f);
        input.x = relative.x; input.z = relative.z;
        input.restartId = state.restartId;
    }

    void ValidateBotChoices()
    {
        const int slot = 1;
        int previousLives = state.lives[2];
        try
        {
            Vector3 attackingPosition = corners[2] * .86f;
            Require(BotShotTarget(slot, attackingPosition) == 2, "A bot targets a nearby playable rival goal");
            state.lives[2] = 0;
            int alternative = BotShotTarget(slot, attackingPosition);
            Require(alternative >= 0 && alternative != slot && alternative != 2, "Bot selects a new scoring lane after elimination");
        }
        finally { state.lives[2] = previousLives; }
    }
}
