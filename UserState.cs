public class UserState
{
    public ConversationStep Step {get;set;}
    public string? ExchangeDirection {get;set;}
    public decimal Amount {get;set;}
}

public enum ConversationStep
{
    None,
    AwaitingAmount,
    AwaitingConfirmation
}