namespace ApecShield.IntegrationTests.Scenario;

/// <summary>What a simulated student does during the exam.</summary>
public enum StudentBehaviour
{
    /// <summary>Hub connected, answers everything correctly and submits.</summary>
    Honest,

    /// <summary>Answers three questions, then switches the tab (reported by the client).</summary>
    SwitchesTab,

    /// <summary>Answers five questions and then the classroom network drops: no heartbeat ever arrives.</summary>
    LosesConnection,
}
