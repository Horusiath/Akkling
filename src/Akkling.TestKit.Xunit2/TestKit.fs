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

let inline probe (tck: Tck) : TestProbe = tck.CreateTestProbe()
let inline barrier (tck: Tck) (count: int) : TestBarrier = tck.CreateTestBarrier count
let inline latch (tck: Tck) (count: int) : TestLatch = tck.CreateTestLatch count
let inline testActor (tck: Tck) (name: string) : IActorRef<'t> = typed <| tck.CreateTestActor name
let inline monitor (tck: Tck) (ref: IActorRef<'t>) : unit = tck.Watch(untyped ref) |> ignore
let inline demonitor (tck: Tck) (ref: IActorRef<'t>) : unit = tck.Unwatch(untyped ref) |> ignore

let expectMsg (tck: Tck) (msg: 't) : 't option =
    let reply = tck.ExpectMsg<'t>(msg, Nullable(), "")

    if reply <> Unchecked.defaultof<'t> then
        Some reply
    else
        None

let expectMsgWithin (tck: Tck) (timeout: TimeSpan) (msg: 't) : 't option =
    let reply = tck.ExpectMsg<'t>(msg, Nullable(timeout), "")

    if reply <> Unchecked.defaultof<'t> then
        Some reply
    else
        None

let expectMsgFilter (tck: Tck) (predicate: 't -> bool) : 't option =
    let reply = tck.ExpectMsg<'t>(Predicate<'t>(predicate))

    if reply <> Unchecked.defaultof<'t> then
        Some reply
    else
        None

let expectMsgFilterWithin (tck: Tck) (timeout: TimeSpan) (predicate: 't -> bool) : 't option =
    let reply = tck.ExpectMsg<'t>(Predicate<'t>(predicate), Nullable(timeout))

    if reply <> Unchecked.defaultof<'t> then
        Some reply
    else
        None

let inline expectNoMsg (tck: Tck) : unit = tck.ExpectNoMsg()
let inline expectNoMsgWithin (tck: Tck) (timeout: TimeSpan) : unit = tck.ExpectNoMsg timeout

let inline expectMsgAllOf (tck: Tck) (messages: 't seq) : unit =
    Array.ofSeq messages |> tck.ExpectMsgAllOf |> ignore

let inline expectMsgAnyOf (tck: Tck) (messages: 't seq) : unit =
    tck.ExpectMsgAnyOf(Array.ofSeq messages) |> ignore

let inline expectTerminated (tck: Tck) (ref: IActorRef<'t>) : bool =
    tck.ExpectTerminated(untyped ref, Nullable(), "").AddressTerminated

let inline expectTerminatedWithin (timeout: TimeSpan) (tck: Tck) (ref: IActorRef<'t>) : bool =
    tck.ExpectTerminated(untyped ref, Nullable(timeout), "").AddressTerminated

let inline ignoreMessages (tck: Tck) (predicate: obj -> bool) : unit =
    tck.IgnoreMessages(Func<obj, bool>(predicate))

let inline receiveN (tck: Tck) (n: int) : obj seq =
    tck.ReceiveN(n) :> System.Collections.Generic.IEnumerable<obj>

let inline receiveOne (tck: Tck) : 't = tck.ReceiveOne() :?> 't

let inline receiveOneWithin (tck: Tck) (timeout: TimeSpan) : 't =
    tck.ReceiveOne(Nullable(timeout)) :?> 't

let inline within (tck: Tck) (max: TimeSpan) (fn: unit -> 't) : 't = tck.Within(max, Func<'t>(fn))

let inline deadLettersEvents<'t> (tck: Tck) : IEventFilterApplier = tck.EventFilter.DeadLetter(typeof<'t>)
let inline exnEvents<'t when 't :> exn> (tck: Tck) : IEventFilterApplier = tck.EventFilter.Exception(typeof<'t>)
let inline errorEvents (tck: Tck) : IEventFilterApplier = tck.EventFilter.Error()
let inline warningEvents (tck: Tck) : IEventFilterApplier = tck.EventFilter.Warning()
let inline infoEvents (tck: Tck) : IEventFilterApplier = tck.EventFilter.Info()
let inline debugEvents (tck: Tck) : IEventFilterApplier = tck.EventFilter.Debug()

let inline expectEvent (n: int) (applier: IEventFilterApplier) (fn: unit -> 't) : 't = applier.Expect(n, Func<'t>(fn))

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
