//-----------------------------------------------------------------------
// <copyright file="TestKit.fs" company="Akka.NET Project">
//     Copyright (C) 2009-2026 Lightbend Inc. <https://www.lightbend.com>
//     Copyright (C) 2013-2026 Akka.NET project <https://github.com/akkadotnet/akka.net>
//     Copyright (C) 2015-2026 Bartosz Sypytkowski, Vagif Abilov and contributors <https://github.com/Horusiath/Akkling>
// </copyright>
//-----------------------------------------------------------------------

module Akkling.TestKit.Xunit2

open System
open Akkling
open Akka.TestKit
open Akka.TestKit.Xunit2

type Tck = TestKit


let testConfig = Akka.TestKit.Configs.TestConfigs.TestSchedulerConfig

/// <summary>
/// Runs a test case function in context of TestKit aware actor system.
/// </summary>
/// <param name="config">Configuration used for actor system initialization.</param>
/// <param name="fn">Test case function</param>
let test (config: Akka.Configuration.Config) (fn: Tck -> unit) =
    use system = System.create "test-system" (config.WithFallback testConfig)
    use tck = new TestKit(system)
    fn tck

/// <summary>
/// Runs a test case function using default configuration.
/// </summary>
let testDefault fn =
    use system = System.create "test-system" testConfig
    use tck = new TestKit(system)
    fn tck

/// <summary>
/// Creates a new <see cref="T:Akka.TestKit.TestProbe"/>: a lightweight test actor with its own message queue
/// and its own set of expectation methods, independent of the TestKit's default test actor.
/// </summary>
let inline probe (tck: Tck) : TestProbe = tck.CreateTestProbe()

/// <summary>
/// Creates a <see cref="T:Akka.TestKit.TestBarrier"/> for synchronizing <paramref name="count"/> parties.
/// Waiting on it always uses a timeout (5 seconds by default). Note that, despite the Akka.TestKit documentation,
/// <c>Await</c> does not throw when the timeout elapses: it returns as if all parties had arrived.
/// </summary>
let inline barrier (tck: Tck) (count: int) : TestBarrier = tck.CreateTestBarrier count

/// <summary>
/// Creates a <see cref="T:Akka.TestKit.TestLatch"/> (countdown latch) that opens after <paramref name="count"/> countdowns.
/// Waiting on it always uses a timeout (5 seconds by default) and throws if the timeout elapses.
/// </summary>
let inline latch (tck: Tck) (count: int) : TestLatch = tck.CreateTestLatch count

/// <summary>
/// Creates an additional test actor with the given <paramref name="name"/>. Messages sent to it are placed
/// in the TestKit's message queue and can be checked with the expect and receive functions.
/// </summary>
let inline testActor (tck: Tck) (name: string) : IActorRef<'t> = typed <| tck.CreateTestActor name

/// <summary>
/// Makes the TestKit's test actor watch <paramref name="ref"/>, so that a Terminated message is received
/// when the watched actor stops. Use <c>expectTerminated</c> to assert it.
/// </summary>
let inline monitor (tck: Tck) (ref: IActorRef<'t>) : unit = tck.Watch(untyped ref) |> ignore

/// <summary>
/// Makes the TestKit's test actor stop watching <paramref name="ref"/>.
/// </summary>
let inline demonitor (tck: Tck) (ref: IActorRef<'t>) : unit = tck.Unwatch(untyped ref) |> ignore

/// <summary>
/// Receives one message and asserts that it is of type 't and equals <paramref name="msg"/>.
/// The wait time is bounded by the enclosing <c>within</c> block, if any; otherwise by the
/// "akka.test.single-expect-default" config value. Fails if no message arrives in time or if the message doesn't match.
/// Returns the received message.
/// </summary>
let expectMsg (tck: Tck) (msg: 't) : 't =
    tck.ExpectMsg<'t>(msg, Nullable(), "")

/// <summary>
/// Receives one message and asserts that it is of type 't and equals <paramref name="msg"/>.
/// Fails if no message arrives within <paramref name="timeout"/> or if the message doesn't match.
/// Returns the received message.
/// </summary>
let expectMsgWithin (tck: Tck) (timeout: TimeSpan) (msg: 't) : 't =
    tck.ExpectMsg<'t>(msg, Nullable(timeout), "")

/// <summary>
/// Receives one message and asserts that it is of type 't and satisfies <paramref name="predicate"/>.
/// Unlike <c>fishForMessage</c>, this checks only the next message and fails if it doesn't match.
/// The wait time is bounded by the enclosing <c>within</c> block, if any; otherwise by the
/// "akka.test.single-expect-default" config value.
/// Returns the received message.
/// </summary>
let expectMsgFilter (tck: Tck) (predicate: 't -> bool) : 't =
    tck.ExpectMsg<'t>(Predicate<'t>(predicate))

/// <summary>
/// Receives one message and asserts that it is of type 't and satisfies <paramref name="predicate"/>.
/// Unlike <c>fishForMessageWithin</c>, this checks only the next message and fails if it doesn't match.
/// Fails if no message arrives within <paramref name="timeout"/>.
/// Returns the received message.
/// </summary>
let expectMsgFilterWithin (tck: Tck) (timeout: TimeSpan) (predicate: 't -> bool) : 't =
    tck.ExpectMsg<'t>(Predicate<'t>(predicate), Nullable(timeout))

/// <summary>
/// Asserts that no message is received. The wait time is bounded by the enclosing <c>within</c> block, if any;
/// otherwise by the "akka.test.expect-no-message-default" config value.
/// </summary>
let inline expectNoMsg (tck: Tck) : unit = tck.ExpectNoMsg()

/// <summary>
/// Asserts that no message is received during <paramref name="timeout"/>.
/// </summary>
let inline expectNoMsgWithin (tck: Tck) (timeout: TimeSpan) : unit = tck.ExpectNoMsg timeout

/// <summary>
/// Receives as many messages as there are in <paramref name="messages"/> and asserts that each expected
/// message is received exactly once, in any order. Fails if a received message is not among the expected ones,
/// or if not all messages arrive within the enclosing <c>within</c> block or the default timeout.
/// </summary>
let inline expectMsgAllOf (tck: Tck) (messages: 't seq) : unit =
    Array.ofSeq messages |> tck.ExpectMsgAllOf |> ignore

/// <summary>
/// Receives one message and asserts that it equals one of <paramref name="messages"/>.
/// Fails if no message arrives within the enclosing <c>within</c> block or the default timeout.
/// </summary>
let inline expectMsgAnyOf (tck: Tck) (messages: 't seq) : unit =
    tck.ExpectMsgAnyOf(Array.ofSeq messages) |> ignore

/// <summary>
/// Receives one message and asserts that it is the Terminated message for <paramref name="ref"/>.
/// The actor must be watched first, see <c>monitor</c>. The wait time is bounded by the enclosing <c>within</c> block,
/// if any; otherwise by the "akka.test.single-expect-default" config value.
/// Returns the received <see cref="T:Akka.Actor.Terminated"/> message.
/// </summary>
let inline expectTerminated (tck: Tck) (ref: IActorRef<'t>) : Akka.Actor.Terminated =
    tck.ExpectTerminated(untyped ref, Nullable(), "")

/// <summary>
/// Receives one message and asserts that it is the Terminated message for <paramref name="ref"/>.
/// The actor must be watched first, see <c>monitor</c>. Fails if no message arrives within <paramref name="timeout"/>.
/// Returns the received <see cref="T:Akka.Actor.Terminated"/> message.
/// </summary>
let inline expectTerminatedWithin (tck: Tck) (timeout: TimeSpan) (ref: IActorRef<'t>) : Akka.Actor.Terminated =
    tck.ExpectTerminated(untyped ref, Nullable(timeout), "")

/// <summary>
/// Makes the TestKit's test actor ignore all incoming messages for which <paramref name="predicate"/>
/// returns true. Ignored messages are not placed in the queue, so expect and receive functions never see them.
/// </summary>
let inline ignoreMessages (tck: Tck) (predicate: obj -> bool) : unit =
    tck.IgnoreMessages(Func<obj, bool>(predicate))

/// <summary>
/// Receives <paramref name="n"/> messages of any type and returns them in the order received.
/// Fails if they don't all arrive within the enclosing <c>within</c> block or the default timeout.
/// </summary>
let inline receiveN (tck: Tck) (n: int) : obj seq =
    tck.ReceiveN(n) :> System.Collections.Generic.IEnumerable<obj>

/// <summary>
/// Receives one message and casts it to 't. Waits for the "akka.test.single-expect-default" timeout.
/// Does not fail on timeout: returns null instead, or throws NullReferenceException if 't is a value type.
/// Throws InvalidCastException if the message is not of type 't.
/// Use <c>tryReceiveOne</c> to get an option that is None on timeout.
/// </summary>
let inline receiveOne (tck: Tck) : 't = tck.ReceiveOne() :?> 't

/// <summary>
/// Receives one message and casts it to 't, waiting at most <paramref name="timeout"/>.
/// Does not fail on timeout: returns null instead, or throws NullReferenceException if 't is a value type.
/// Throws InvalidCastException if the message is not of type 't.
/// Use <c>tryReceiveOneWithin</c> to get an option that is None on timeout.
/// </summary>
let inline receiveOneWithin (tck: Tck) (timeout: TimeSpan) : 't =
    tck.ReceiveOne(Nullable(timeout)) :?> 't

/// <summary>
/// Receives one message and casts it to 't. Waits for the "akka.test.single-expect-default" timeout.
/// Returns Some message if a message was received, or None on timeout (it does not fail the test).
/// Throws InvalidCastException if the message is not of type 't.
/// </summary>
let inline tryReceiveOne (tck: Tck) : 't option =
    match tck.ReceiveOne() with
    | null -> None
    | msg -> Some(msg :?> 't)

/// <summary>
/// Receives one message and casts it to 't, waiting at most <paramref name="timeout"/>.
/// Returns Some message if a message was received, or None on timeout (it does not fail the test).
/// Throws InvalidCastException if the message is not of type 't.
/// </summary>
let inline tryReceiveOneWithin (tck: Tck) (timeout: TimeSpan) : 't option =
    match tck.ReceiveOne(Nullable(timeout)) with
    | null -> None
    | msg -> Some(msg :?> 't)

/// <summary>
/// Runs <paramref name="fn"/> and asserts that it completes within <paramref name="max"/>.
/// Expect and receive functions called inside <paramref name="fn"/> without an explicit timeout use the time
/// remaining in this block as their timeout. Blocks may be nested.
/// <paramref name="max"/> is scaled by the "akka.test.timefactor" config value.
/// </summary>
let inline within (tck: Tck) (max: TimeSpan) (fn: unit -> 't) : 't = tck.Within(max, Func<'t>(fn))

/// <summary>
/// Creates an event filter for dead letters carrying messages of type 't.
/// Use it with <c>expectEvent</c> or <c>expectEventWithin</c>.
/// </summary>
let inline deadLettersEvents<'t> (tck: Tck) : IEventFilterApplier = tck.EventFilter.DeadLetter(typeof<'t>)

/// <summary>
/// Creates an event filter for Error log events caused by exceptions of type 't.
/// Use it with <c>expectEvent</c> or <c>expectEventWithin</c>.
/// </summary>
let inline exnEvents<'t when 't :> exn> (tck: Tck) : IEventFilterApplier = tck.EventFilter.Exception(typeof<'t>)

/// <summary>
/// Creates an event filter for all Error log events.
/// Use it with <c>expectEvent</c> or <c>expectEventWithin</c>.
/// </summary>
let inline errorEvents (tck: Tck) : IEventFilterApplier = tck.EventFilter.Error()

/// <summary>
/// Creates an event filter for all Warning log events.
/// Use it with <c>expectEvent</c> or <c>expectEventWithin</c>.
/// </summary>
let inline warningEvents (tck: Tck) : IEventFilterApplier = tck.EventFilter.Warning()

/// <summary>
/// Creates an event filter for all Info log events.
/// Use it with <c>expectEvent</c> or <c>expectEventWithin</c>.
/// </summary>
let inline infoEvents (tck: Tck) : IEventFilterApplier = tck.EventFilter.Info()

/// <summary>
/// Creates an event filter for all Debug log events.
/// Use it with <c>expectEvent</c> or <c>expectEventWithin</c>.
/// </summary>
let inline debugEvents (tck: Tck) : IEventFilterApplier = tck.EventFilter.Debug()

/// <summary>
/// Runs <paramref name="fn"/> and asserts that exactly <paramref name="n"/> events matching
/// <paramref name="applier"/> are logged while it runs. Fails if more events are logged, or if fewer arrive
/// before the "akka.test.filter-leeway" timeout. Matching events are not passed on to the log.
/// Returns the result of <paramref name="fn"/>.
/// </summary>
let inline expectEvent (n: int) (applier: IEventFilterApplier) (fn: unit -> 't) : 't = applier.Expect(n, Func<'t>(fn))

/// <summary>
/// Runs <paramref name="fn"/> and asserts that exactly <paramref name="n"/> events matching
/// <paramref name="applier"/> are logged while it runs. Fails if more events are logged, or if fewer arrive
/// within <paramref name="timeout"/>. Matching events are not passed on to the log.
/// Returns the result of <paramref name="fn"/>.
/// </summary>
let inline expectEventWithin (timeout: TimeSpan) (n: int) (applier: IEventFilterApplier) (fn: unit -> 't) : 't =
    applier.Expect(n, timeout, Func<'t>(fn))

/// <summary>
/// Receives messages until <paramref name="predicate"/> returns true and returns the matching message.
/// Messages of other types and messages that don't match are skipped.
/// Fails if no matching message arrives within the default timeout.
/// </summary>
let fishForMessage (tck: Tck) (predicate: 't -> bool) : 't =
    tck.FishForMessage<'t>(Predicate<'t>(predicate), Nullable(), "")

/// <summary>
/// Receives messages until <paramref name="predicate"/> returns true and returns the matching message.
/// Messages of other types and messages that don't match are skipped.
/// Fails if no matching message arrives within <paramref name="timeout"/>.
/// </summary>
let fishForMessageWithin (tck: Tck) (timeout: TimeSpan) (predicate: 't -> bool) : 't =
    tck.FishForMessage<'t>(Predicate<'t>(predicate), Nullable(timeout), "")

/// <summary>
/// Receives messages until <paramref name="predicate"/> returns true. Returns the matching message
/// together with all messages (of any type) received before it.
/// Fails if no matching message arrives within the default timeout.
/// </summary>
let fishForMessageAll (tck: Tck) (predicate: 't -> bool) : 't * obj list =
    let all = Collections.ArrayList()
    let msg = tck.FishForMessage<'t>(Predicate<'t>(predicate), all, Nullable(), "")
    msg, List.ofSeq (Seq.cast<obj> all)

/// <summary>
/// Receives messages until <paramref name="chooser"/> returns Some value and returns that value.
/// Messages of other types and messages for which chooser returns None are skipped.
/// Fails if no matching message arrives within the default timeout.
/// The chooser is evaluated twice on the matching message, so it should be free of side effects.
/// </summary>
let fishForMessageChoose (tck: Tck) (chooser: 't -> 'r option) : 'r =
    tck.FishForMessage<'t>(Predicate<'t>(chooser >> Option.isSome), Nullable(), "")
    |> chooser
    |> Option.get

/// <summary>
/// Receives messages until <paramref name="chooser"/> returns Some value and returns that value.
/// Messages of other types and messages for which chooser returns None are skipped.
/// Fails if no matching message arrives within <paramref name="timeout"/>.
/// The chooser is evaluated twice on the matching message, so it should be free of side effects.
/// </summary>
let fishForMessageChooseWithin (tck: Tck) (timeout: TimeSpan) (chooser: 't -> 'r option) : 'r =
    tck.FishForMessage<'t>(Predicate<'t>(chooser >> Option.isSome), Nullable(timeout), "")
    |> chooser
    |> Option.get

/// <summary>
/// Repeatedly runs <paramref name="assertion"/> until it no longer throws, and fails with the last exception
/// thrown by the assertion if it still throws when the timeout elapses. The wait time is bounded by the enclosing
/// <c>within</c> block, if any; otherwise by the "akka.test.single-expect-default" config value.
/// Use it for assertions on state that becomes true eventually, e.g. after an actor has processed its messages.
/// </summary>
let awaitAssert (tck: Tck) (assertion: unit -> unit) : unit =
    tck.AwaitAssert(Action(assertion), Nullable(), Nullable())

/// <summary>
/// Repeatedly runs <paramref name="assertion"/> until it no longer throws, and fails with the last exception
/// thrown by the assertion if it still throws after <paramref name="timeout"/>.
/// The timeout is scaled by the "akka.test.timefactor" config value.
/// </summary>
let awaitAssertWithin (tck: Tck) (timeout: TimeSpan) (assertion: unit -> unit) : unit =
    tck.AwaitAssert(Action(assertion), Nullable(timeout), Nullable())

/// <summary>
/// Repeatedly runs <paramref name="assertion"/>, waiting <paramref name="interval"/> between attempts,
/// until it no longer throws. Fails with the last exception thrown by the assertion if it still throws
/// after <paramref name="timeout"/>. The timeout is scaled by the "akka.test.timefactor" config value.
/// </summary>
let awaitAssertWithinInterval (tck: Tck) (timeout: TimeSpan) (interval: TimeSpan) (assertion: unit -> unit) : unit =
    tck.AwaitAssert(Action(assertion), Nullable(timeout), Nullable(interval))
