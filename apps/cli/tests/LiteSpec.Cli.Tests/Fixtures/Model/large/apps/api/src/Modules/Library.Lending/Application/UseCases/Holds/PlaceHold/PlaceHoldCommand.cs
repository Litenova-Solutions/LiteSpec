namespace Library.Lending.Application.UseCases.Holds.PlaceHold;

public sealed record PlaceHoldCommand(Guid CopyId, Guid ReaderId);
