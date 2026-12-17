namespace Library.Lending.Application.UseCases.Holds.PlaceHold.Inputs;

public sealed record PlaceHoldCommand(Guid CopyId, Guid ReaderId);
