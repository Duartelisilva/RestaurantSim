namespace RestaurantSim.Contracts.Events;

// Method names the server invokes on clients, one per pushed event. Shared by
// the Infrastructure handlers (send) and the client (subscribe) so the strings
// can't drift apart.
public static class ClientEventNames
{
    public const string GroupArrived = "GroupArrived";
    public const string GroupTurnedAway = "GroupTurnedAway";
    public const string GroupAbandonedQueue = "GroupAbandonedQueue";
    public const string GroupSeated = "GroupSeated";
    public const string GroupDiningStageChanged = "GroupDiningStageChanged";
    public const string ClustersMerged = "ClustersMerged";
    public const string ClusterSplit = "ClusterSplit";
    public const string TableMoveCompleted = "TableMoveCompleted";
    public const string StaffStateChanged = "StaffStateChanged";
    public const string MovementStarted = "MovementStarted";
    public const string GroupLeft = "GroupLeft";
    public const string TableCleaned = "TableCleaned";
    public const string BillPaid = "BillPaid";
}
