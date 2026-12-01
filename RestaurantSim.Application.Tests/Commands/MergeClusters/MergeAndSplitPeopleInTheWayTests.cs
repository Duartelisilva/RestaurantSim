using FluentAssertions;
using MediatR;
using NSubstitute;
using RestaurantSim.Application.Commands.MergeClusters;
using RestaurantSim.Application.Commands.SplitCluster;
using RestaurantSim.Application.Tests.Support;
using RestaurantSim.Domain;
using RestaurantSim.Domain.Abstractions;
using RestaurantSim.Domain.DomainEvents;
using RestaurantSim.Domain.Floor;
using Xunit;

namespace RestaurantSim.Application.Tests.Commands.MergeClusters;

// Tables never slide onto a person.
public class MergeAndSplitPeopleInTheWayTests
{
    private static GridPosition P(int x, int y) => new(x, y);

    private readonly IRestaurantRepository _repository = Substitute.For<IRestaurantRepository>();
    private readonly IPresetRepository<RestaurantConfig> _presetRepository = Substitute.For<IPresetRepository<RestaurantConfig>>();
    private readonly IPublisher _publisher = Substitute.For<IPublisher>();
    private readonly MergeClustersCommandHandler _merge;
    private readonly SplitClusterCommandHandler _split;

    public MergeAndSplitPeopleInTheWayTests()
    {
        _merge = new MergeClustersCommandHandler(_repository, _presetRepository, _publisher);
        _split = new SplitClusterCommandHandler(_repository, _presetRepository, _publisher);
        _presetRepository.GetAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(TestRestaurantConfig.Build());
    }

    [Fact]
    public async Task APersonStandingWhereTheTableWouldSlide_StopsTheMerge_AndNothingMovesAsync()
    {
        var restaurant = TestFloors.Row(1, 0, 2);
        restaurant.Movement.Reservations.Park(P(1, 0), 9);
        _repository.GetAsync(restaurant.RestaurantId, Arg.Any<CancellationToken>()).Returns(restaurant);

        var result = await _merge.Handle(new MergeClustersCommand(restaurant.RestaurantId, new[] { 1, 2 }), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("person");
        restaurant.Floor.Tables.Select(t => t.Position.X).Should().Equal(0, 2);
        restaurant.Floor.Clusters.Should().HaveCount(2);
        await _publisher.DidNotReceiveWithAnyArgs().Publish(default(ClustersMerged)!, default);
    }

    [Fact]
    public async Task APersonStandingOnATablesHomeCell_StopsTheSplitAsync()
    {
        var restaurant = TestFloors.Row(1, 0, 2);
        _repository.GetAsync(restaurant.RestaurantId, Arg.Any<CancellationToken>()).Returns(restaurant);
        await _merge.Handle(new MergeClustersCommand(restaurant.RestaurantId, new[] { 1, 2 }), CancellationToken.None);
        foreach (var table in restaurant.Floor.Tables)
            table.CompleteMove();
        restaurant.Movement.Reservations.Park(P(2, 0), 9);   // table 2's home cell

        var result = await _split.Handle(new SplitClusterCommand(restaurant.RestaurantId, 1), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        restaurant.Floor.Tables.Single(t => t.TableId == 2).Position.Should().Be(P(1, 0));
        restaurant.Floor.Clusters.Should().ContainSingle();
    }
}
