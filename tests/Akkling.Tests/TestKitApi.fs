//-----------------------------------------------------------------------
// <copyright file="TestKitApi.fs" company="Akka.NET Project">
//     Copyright (C) 2009-2026 Lightbend Inc. <https://www.lightbend.com>
//     Copyright (C) 2013-2026 Akka.NET project <https://github.com/akkadotnet/akka.net>
//     Copyright (C) 2013-2026 Bartosz Sypytkowski, Vagif Abilov and contributors <https://github.com/Horusiath/Akkling>
// </copyright>
//-----------------------------------------------------------------------
module Akkling.Tests.TestKitApi

open System
open System.Threading
open System.Threading.Tasks
open Akkling
open Akkling.TestKit.Xunit
open Akka.Actor
open Akka.Event
open Xunit

type ProgressEvent =
    | Started
    | Progress of int
    | Completed of string

let private sendAll (tck: Tck) (messages: obj list) =
    let self: IActorRef<obj> = typed tck.TestActor
    messages |> List.iter (fun m -> self <! m)

/// Shortens the default timeouts, for tests that expect them to elapse.
let private shortTimeouts =
    Configuration.parse
        """
        akka.test {
            single-expect-default = 500ms
            expect-no-message-default = 500ms
            filter-leeway = 500ms
        }
        """

let private shortTimeout = TimeSpan.FromMilliseconds 300.
let private longTimeout = TimeSpan.FromSeconds 3.

[<Fact>]
let ``test should create actor system with given configuration and test config as fallback`` () : unit =
    test (Configuration.parse "akkling.test.value = 42")
    <| fun tck ->
        tck.Sys.Settings.Config.GetInt "akkling.test.value" |> equals 42
        Assert.IsType<Akka.TestKit.TestScheduler>(tck.Sys.Scheduler) |> ignore

[<Fact>]
let ``testDefault should create actor system with test config`` () : unit =
    testDefault
    <| fun tck ->
        tck.Sys.Name |> equals "test-system"
        Assert.IsType<Akka.TestKit.TestScheduler>(tck.Sys.Scheduler) |> ignore

[<Fact>]
let ``probe should receive messages independently of test actor`` () : unit =
    testDefault
    <| fun tck ->
        let p = probe tck
        let pref: IActorRef<ProgressEvent> = typed p.Ref
        pref <! Started

        p.ExpectMsg Started |> ignore
        expectNoMsgWithin tck shortTimeout

[<Fact>]
let ``barrier should release all parties when they all arrive`` () : unit =
    testDefault
    <| fun tck ->
        let b = barrier tck 2
        let other = Task.Run(fun () -> b.Await longTimeout)

        b.Await longTimeout
        other.Wait longTimeout |> equals true

[<Fact>]
let ``barrier should return after timeout without failing when not all parties arrive`` () : unit =
    testDefault
    <| fun tck ->
        let b = barrier tck 2
        let stopwatch = Diagnostics.Stopwatch.StartNew()

        // Akka.TestKit's TestBarrier ignores the timeout result, so Await doesn't throw.
        b.Await shortTimeout
        Assert.True(stopwatch.Elapsed >= shortTimeout - TimeSpan.FromMilliseconds 50.)

[<Fact>]
let ``latch should open after given number of countdowns`` () : unit =
    testDefault
    <| fun tck ->
        let l = latch tck 2
        l.CountDown()
        l.IsOpen |> equals false

        l.CountDown()
        l.Ready longTimeout
        l.IsOpen |> equals true

[<Fact>]
let ``latch should fail when not counted down within timeout`` () : unit =
    testDefault
    <| fun tck ->
        let l = latch tck 2
        l.CountDown()

        Assert.ThrowsAny<exn>(fun () -> l.Ready shortTimeout) |> ignore

[<Fact>]
let ``testActor should create named actor forwarding messages to test kit queue`` () : unit =
    testDefault
    <| fun tck ->
        let aref: IActorRef<ProgressEvent> = testActor tck "my-test-actor"
        aref.Path.Name |> equals "my-test-actor"

        aref <! Progress 1
        expectMsg tck (Progress 1) |> ignore

[<Fact>]
let ``monitor should deliver Terminated message when watched actor stops`` () : unit =
    testDefault
    <| fun tck ->
        let aref = spawnAnonymous tck (props Behaviors.ignore)
        monitor tck aref
        (retype aref) <! PoisonPill.Instance

        let terminated = expectMsgFilter tck (fun (_: Terminated) -> true)
        terminated.ActorRef |> equals (untyped aref)

[<Fact>]
let ``demonitor should stop delivering Terminated message`` () : unit =
    testDefault
    <| fun tck ->
        let aref = spawnAnonymous tck (props Behaviors.ignore)
        monitor tck aref
        demonitor tck aref
        (retype aref) <! PoisonPill.Instance

        expectNoMsgWithin tck shortTimeout

[<Fact>]
let ``expectMsg should return received message even if it is the default value`` () : unit =
    testDefault
    <| fun tck ->
        sendAll tck [ box 0; box 42 ]

        expectMsg tck 0 |> equals 0
        expectMsg tck 42 |> equals 42

[<Fact>]
let ``expectMsg should fail when received message is different`` () : unit =
    testDefault
    <| fun tck ->
        sendAll tck [ box (Progress 1) ]

        Assert.ThrowsAny<exn>(fun () -> expectMsg tck (Progress 2) |> ignore) |> ignore

[<Fact>]
let ``expectMsgWithin should return received message even if it is the default value`` () : unit =
    testDefault
    <| fun tck ->
        sendAll tck [ box false ]

        expectMsgWithin tck longTimeout false |> equals false

[<Fact>]
let ``expectMsgWithin should fail when no message is received within timeout`` () : unit =
    testDefault
    <| fun tck ->
        Assert.ThrowsAny<exn>(fun () -> expectMsgWithin tck shortTimeout Started |> ignore)
        |> ignore

[<Fact>]
let ``expectMsgFilter should return received message even if it is the default value`` () : unit =
    testDefault
    <| fun tck ->
        sendAll tck [ box 0 ]

        expectMsgFilter tck (fun (n: int) -> n = 0) |> equals 0

[<Fact>]
let ``expectMsgFilter should fail when received message does not satisfy predicate`` () : unit =
    testDefault
    <| fun tck ->
        sendAll tck [ box (Progress 5) ]

        Assert.ThrowsAny<exn>(fun () ->
            expectMsgFilter tck (function
                | Progress n -> n > 10
                | _ -> false)
            |> ignore)
        |> ignore

[<Fact>]
let ``expectMsgFilterWithin should return received message satisfying predicate`` () : unit =
    testDefault
    <| fun tck ->
        sendAll tck [ box (Progress 5) ]

        expectMsgFilterWithin tck longTimeout (function
            | Progress n -> n > 0
            | _ -> false)
        |> equals (Progress 5)

[<Fact>]
let ``expectMsgFilterWithin should fail when no message is received within timeout`` () : unit =
    testDefault
    <| fun tck ->
        Assert.ThrowsAny<exn>(fun () ->
            expectMsgFilterWithin tck shortTimeout (fun (_: ProgressEvent) -> true)
            |> ignore)
        |> ignore

[<Fact>]
let ``expectNoMsg should pass when no message is received`` () : unit =
    test shortTimeouts <| fun tck -> expectNoMsg tck

[<Fact>]
let ``expectNoMsg should fail when a message is received`` () : unit =
    test shortTimeouts
    <| fun tck ->
        sendAll tck [ box Started ]

        Assert.ThrowsAny<exn>(fun () -> expectNoMsg tck) |> ignore

[<Fact>]
let ``expectNoMsgWithin should pass when no message is received within timeout`` () : unit =
    testDefault <| fun tck -> expectNoMsgWithin tck shortTimeout

[<Fact>]
let ``expectNoMsgWithin should fail when a message is received within timeout`` () : unit =
    testDefault
    <| fun tck ->
        sendAll tck [ box Started ]

        Assert.ThrowsAny<exn>(fun () -> expectNoMsgWithin tck shortTimeout) |> ignore

[<Fact>]
let ``expectMsgAllOf should accept all messages in any order`` () : unit =
    testDefault
    <| fun tck ->
        sendAll tck [ box (Progress 3); box (Progress 1); box (Progress 2) ]

        expectMsgAllOf tck [ Progress 1; Progress 2; Progress 3 ]
        expectNoMsgWithin tck shortTimeout

[<Fact>]
let ``expectMsgAllOf should fail when an unexpected message is received`` () : unit =
    testDefault
    <| fun tck ->
        sendAll tck [ box (Progress 1); box (Progress 2); box (Progress 4) ]

        Assert.ThrowsAny<exn>(fun () -> expectMsgAllOf tck [ Progress 1; Progress 2; Progress 3 ])
        |> ignore

[<Fact>]
let ``expectMsgAnyOf should accept a message equal to one of given messages`` () : unit =
    testDefault
    <| fun tck ->
        sendAll tck [ box (Progress 2) ]

        expectMsgAnyOf tck [ Progress 1; Progress 2; Progress 3 ]

[<Fact>]
let ``expectMsgAnyOf should fail when received message is not one of given messages`` () : unit =
    testDefault
    <| fun tck ->
        sendAll tck [ box (Progress 5) ]

        Assert.ThrowsAny<exn>(fun () -> expectMsgAnyOf tck [ Progress 1; Progress 2; Progress 3 ])
        |> ignore

[<Fact>]
let ``expectTerminated should return Terminated message of the stopped actor`` () : unit =
    testDefault
    <| fun tck ->
        let aref = spawnAnonymous tck (props Behaviors.ignore)
        monitor tck aref
        (retype aref) <! PoisonPill.Instance

        let terminated = expectTerminated tck aref
        terminated.ActorRef |> equals (untyped aref)
        terminated.AddressTerminated |> equals false

[<Fact>]
let ``expectTerminatedWithin should return Terminated message of the stopped actor`` () : unit =
    testDefault
    <| fun tck ->
        let aref = spawnAnonymous tck (props Behaviors.ignore)
        monitor tck aref
        (retype aref) <! PoisonPill.Instance

        let terminated = expectTerminatedWithin tck longTimeout aref
        terminated.ActorRef |> equals (untyped aref)

[<Fact>]
let ``expectTerminatedWithin should fail when actor is not terminated within timeout`` () : unit =
    testDefault
    <| fun tck ->
        let aref = spawnAnonymous tck (props Behaviors.ignore)
        monitor tck aref

        Assert.ThrowsAny<exn>(fun () -> expectTerminatedWithin tck shortTimeout aref |> ignore)
        |> ignore

[<Fact>]
let ``ignoreMessages should drop messages matching predicate`` () : unit =
    testDefault
    <| fun tck ->
        ignoreMessages tck (fun m -> m :? string)
        sendAll tck [ box "ignored"; box (Progress 1); box "ignored too"; box (Progress 2) ]

        expectMsg tck (Progress 1) |> ignore
        expectMsg tck (Progress 2) |> ignore
        expectNoMsgWithin tck shortTimeout

[<Fact>]
let ``receiveN should return given number of messages in received order`` () : unit =
    testDefault
    <| fun tck ->
        sendAll tck [ box Started; box 1; box "text"; box (Completed "done") ]

        receiveN tck 3 |> List.ofSeq |> equals [ box Started; box 1; box "text" ]
        expectMsg tck (Completed "done") |> ignore

[<Fact>]
let ``receiveN should fail when not enough messages are received`` () : unit =
    test shortTimeouts
    <| fun tck ->
        sendAll tck [ box Started ]

        Assert.ThrowsAny<exn>(fun () -> receiveN tck 2 |> ignore) |> ignore

[<Fact>]
let ``receiveOne should return message when a message is received`` () : unit =
    testDefault
    <| fun tck ->
        sendAll tck [ box 0 ]

        receiveOne tck |> equals 0

[<Fact>]
let ``receiveOne should throw InvalidCastException when message has a different type`` () : unit =
    testDefault
    <| fun tck ->
        sendAll tck [ box "text" ]

        Assert.Throws<InvalidCastException>(fun () -> receiveOne tck |> (fun (_: int) -> ()))
        |> ignore

[<Fact>]
let ``receiveOneWithin should return message when a message is received`` () : unit =
    testDefault
    <| fun tck ->
        sendAll tck [ box (Progress 5) ]

        receiveOneWithin tck longTimeout |> equals (Progress 5)

[<Fact>]
let ``receiveOneWithin should return null on timeout for reference types`` () : unit =
    testDefault
    <| fun tck ->
        let msg: string = receiveOneWithin tck shortTimeout
        Assert.Null msg

[<Fact>]
let ``receiveOneWithin should throw NullReferenceException on timeout for value types`` () : unit =
    testDefault
    <| fun tck ->
        Assert.Throws<NullReferenceException>(fun () -> receiveOneWithin tck shortTimeout |> (fun (_: int) -> ()))
        |> ignore

[<Fact>]
let ``tryReceiveOne should return Some message when a message is received`` () : unit =
    testDefault
    <| fun tck ->
        sendAll tck [ box 0 ]

        tryReceiveOne tck |> equals (Some 0)

[<Fact>]
let ``tryReceiveOne should throw InvalidCastException when message has a different type`` () : unit =
    testDefault
    <| fun tck ->
        sendAll tck [ box "text" ]

        Assert.Throws<InvalidCastException>(fun () -> tryReceiveOne tck |> (fun (_: int option) -> ()))
        |> ignore

[<Fact>]
let ``tryReceiveOneWithin should return Some message when a message is received`` () : unit =
    testDefault
    <| fun tck ->
        sendAll tck [ box (Progress 5) ]

        tryReceiveOneWithin tck longTimeout |> equals (Some(Progress 5))

[<Fact>]
let ``tryReceiveOneWithin should return None on timeout`` () : unit =
    testDefault
    <| fun tck ->
        tryReceiveOneWithin tck shortTimeout |> equals (None: int option)
        tryReceiveOneWithin tck shortTimeout |> equals (None: ProgressEvent option)

[<Fact>]
let ``within should return result of function completed in time`` () : unit =
    testDefault
    <| fun tck ->
        sendAll tck [ box Started ]

        within tck longTimeout (fun () -> expectMsg tck Started) |> equals Started

[<Fact>]
let ``within should fail when function takes longer than given time`` () : unit =
    testDefault
    <| fun tck ->
        Assert.ThrowsAny<exn>(fun () -> within tck shortTimeout (fun () -> Thread.Sleep 1000))
        |> ignore

[<Fact>]
let ``deadLettersEvents should match dead letters of given message type`` () : unit =
    testDefault
    <| fun tck ->
        let deadLetters: IActorRef<ProgressEvent> = typed tck.Sys.DeadLetters

        expectEvent 1 (deadLettersEvents<ProgressEvent> tck) (fun () -> deadLetters <! Started)

[<Fact>]
let ``exnEvents should match error events caused by given exception type`` () : unit =
    testDefault
    <| fun tck ->
        expectEvent 1 (exnEvents<InvalidOperationException> tck) (fun () ->
            tck.Sys.Log.Error(InvalidOperationException "boom", "Operation failed"))

[<Fact>]
let ``errorEvents should match error events`` () : unit =
    testDefault
    <| fun tck -> expectEvent 1 (errorEvents tck) (fun () -> tck.Sys.Log.Error "error")

[<Fact>]
let ``warningEvents should match warning events`` () : unit =
    testDefault
    <| fun tck -> expectEvent 1 (warningEvents tck) (fun () -> tck.Sys.Log.Warning "warning")

[<Fact>]
let ``infoEvents should match info events`` () : unit =
    testDefault
    <| fun tck -> expectEvent 1 (infoEvents tck) (fun () -> tck.Sys.Log.Info "info")

[<Fact>]
let ``debugEvents should match debug events`` () : unit =
    test (Configuration.parse "akka.loglevel = DEBUG")
    <| fun tck -> expectEvent 1 (debugEvents tck) (fun () -> tck.Sys.Log.Debug "debug")

[<Fact>]
let ``expectEvent should return result of function when expected events are logged`` () : unit =
    testDefault
    <| fun tck ->
        expectEvent 2 (warningEvents tck) (fun () ->
            tck.Sys.Log.Warning "first"
            tck.Sys.Log.Warning "second"
            42)
        |> equals 42

[<Fact>]
let ``expectEvent should fail when fewer events are logged`` () : unit =
    test shortTimeouts
    <| fun tck ->
        Assert.ThrowsAny<exn>(fun () -> expectEvent 2 (warningEvents tck) (fun () -> tck.Sys.Log.Warning "only one"))
        |> ignore

[<Fact>]
let ``expectEventWithin should return result of function when expected events are logged`` () : unit =
    testDefault
    <| fun tck ->
        expectEventWithin longTimeout 1 (warningEvents tck) (fun () ->
            tck.Sys.Log.Warning "warning"
            "done")
        |> equals "done"

[<Fact>]
let ``expectEventWithin should fail when fewer events are logged within timeout`` () : unit =
    testDefault
    <| fun tck ->
        Assert.ThrowsAny<exn>(fun () ->
            expectEventWithin shortTimeout 2 (warningEvents tck) (fun () -> tck.Sys.Log.Warning "only one"))
        |> ignore

[<Fact>]
let ``fishForMessage should skip non-matching messages and return the matching one`` () : unit =
    testDefault
    <| fun tck ->
        sendAll tck [ box Started; box (Progress 10); box (Progress 50); box (Completed "done") ]

        fishForMessage tck (function
            | Progress n -> n > 20
            | _ -> false)
        |> equals (Progress 50)

        expectMsg tck (Completed "done") |> ignore

[<Fact>]
let ``fishForMessage should skip messages of other types`` () : unit =
    testDefault
    <| fun tck ->
        sendAll tck [ box "noise"; box 42; box (Progress 1) ]

        fishForMessage tck (fun (_: ProgressEvent) -> true) |> equals (Progress 1)

[<Fact>]
let ``fishForMessageWithin should return matching message received within timeout`` () : unit =
    testDefault
    <| fun tck ->
        sendAll tck [ box Started; box (Completed "ok") ]

        fishForMessageWithin tck longTimeout (function
            | Completed _ -> true
            | _ -> false)
        |> equals (Completed "ok")

[<Fact>]
let ``fishForMessageWithin should fail when no message matches within timeout`` () : unit =
    testDefault
    <| fun tck ->
        sendAll tck [ box Started; box (Progress 10) ]

        Assert.ThrowsAny<exn>(fun () ->
            fishForMessageWithin tck shortTimeout (function
                | Completed _ -> true
                | _ -> false)
            |> ignore)
        |> ignore

[<Fact>]
let ``fishForMessageAll should return matching message and all skipped messages`` () : unit =
    testDefault
    <| fun tck ->
        sendAll tck [ box "noise"; box Started; box (Progress 10); box (Completed "done") ]

        let msg, skipped =
            fishForMessageAll tck (function
                | Completed _ -> true
                | _ -> false)

        msg |> equals (Completed "done")
        skipped |> equals [ box "noise"; box Started; box (Progress 10) ]

[<Fact>]
let ``fishForMessageChoose should return value extracted from the matching message`` () : unit =
    testDefault
    <| fun tck ->
        sendAll tck [ box "noise"; box Started; box (Progress 10); box (Completed "done") ]

        fishForMessageChoose tck (function
            | Completed result -> Some result
            | _ -> None)
        |> equals "done"

[<Fact>]
let ``fishForMessageChooseWithin should return value extracted within timeout`` () : unit =
    testDefault
    <| fun tck ->
        sendAll tck [ box Started; box (Progress 75) ]

        fishForMessageChooseWithin tck longTimeout (function
            | Progress n -> Some n
            | _ -> None)
        |> equals 75

[<Fact>]
let ``fishForMessageChooseWithin should fail when no message matches within timeout`` () : unit =
    testDefault
    <| fun tck ->
        sendAll tck [ box Started; box (Progress 10) ]

        Assert.ThrowsAny<exn>(fun () ->
            fishForMessageChooseWithin tck shortTimeout (function
                | Completed result -> Some result
                | _ -> None)
            |> ignore)
        |> ignore

/// Returns an event that is set after the given delay.
let private setAfter (delay: TimeSpan) =
    let evt = new ManualResetEventSlim(false)
    Task.Delay(delay).ContinueWith(fun (_: Task) -> evt.Set()) |> ignore
    evt

[<Fact>]
let ``awaitAssert should pass when assertion eventually succeeds`` () : unit =
    testDefault
    <| fun tck ->
        use evt = setAfter (TimeSpan.FromMilliseconds 200.)

        awaitAssert tck (fun () -> evt.IsSet |> equals true)

[<Fact>]
let ``awaitAssert should fail with last exception when assertion never succeeds`` () : unit =
    test shortTimeouts
    <| fun tck ->
        let mutable attempts = 0

        let e =
            Assert.Throws<InvalidOperationException>(fun () ->
                awaitAssert tck (fun () ->
                    attempts <- attempts + 1
                    raise (InvalidOperationException(sprintf "attempt %d" attempts))))

        e.Message |> equals (sprintf "attempt %d" attempts)

[<Fact>]
let ``awaitAssertWithin should pass when assertion succeeds within timeout`` () : unit =
    testDefault
    <| fun tck ->
        use evt = setAfter (TimeSpan.FromMilliseconds 200.)

        awaitAssertWithin tck longTimeout (fun () -> evt.IsSet |> equals true)

[<Fact>]
let ``awaitAssertWithin should fail when assertion does not succeed within timeout`` () : unit =
    testDefault
    <| fun tck ->
        use evt = setAfter longTimeout

        Assert.ThrowsAny<exn>(fun () -> awaitAssertWithin tck shortTimeout (fun () -> evt.IsSet |> equals true))
        |> ignore

[<Fact>]
let ``awaitAssertWithinInterval should pass when assertion succeeds within timeout`` () : unit =
    testDefault
    <| fun tck ->
        use evt = setAfter (TimeSpan.FromMilliseconds 200.)

        awaitAssertWithinInterval tck longTimeout (TimeSpan.FromMilliseconds 50.) (fun () -> evt.IsSet |> equals true)

[<Fact>]
let ``awaitAssertWithinInterval should wait given interval between attempts`` () : unit =
    testDefault
    <| fun tck ->
        let stopwatch = Diagnostics.Stopwatch.StartNew()
        let attempts = Collections.Generic.List<TimeSpan>()

        Assert.ThrowsAny<exn>(fun () ->
            awaitAssertWithinInterval tck (TimeSpan.FromMilliseconds 1000.) (TimeSpan.FromMilliseconds 200.) (fun () ->
                attempts.Add stopwatch.Elapsed
                failwith "not yet"))
        |> ignore

        // Check only the first attempts: when the timeout is reached, Akka.TestKit retries without waiting.
        Assert.True(attempts.Count >= 3)
        Assert.True(attempts[1] - attempts[0] >= TimeSpan.FromMilliseconds 150.)
        Assert.True(attempts[2] - attempts[1] >= TimeSpan.FromMilliseconds 150.)
