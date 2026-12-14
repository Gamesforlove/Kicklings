using EventBusSystem;
using System.Collections.Generic;
using System;

namespace InMatchNarrativeSystem
{
    public class InMatchEventMapper
    {
        public static readonly Dictionary<Type, InMatchEventName> EventNameMap = new()
        {
            { typeof(GoalEvent), InMatchEventName.Goal },
            { typeof(PlayerScored), InMatchEventName.PlayerScored },
            { typeof(OpponentScored), InMatchEventName.OpponentScored },
            { typeof(OutEvent),  InMatchEventName.Out },
        };
    }
}
