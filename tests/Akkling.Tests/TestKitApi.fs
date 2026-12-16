//-----------------------------------------------------------------------
// <copyright file="TestKitApi.fs" company="Akka.NET Project">
//     Copyright (C) 2009-2026 Lightbend Inc. <https://www.lightbend.com>
//     Copyright (C) 2013-2026 Akka.NET project <https://github.com/akkadotnet/akka.net>
//     Copyright (C) 2013-2026 Bartosz Sypytkowski, Vagif Abilov and contributors <https://github.com/Horusiath/Akkling>
// </copyright>
//-----------------------------------------------------------------------
module Akkling.Tests.TestKitApi

open System
open Akkling
open Akkling.TestKit.Xunit
open Akka.Actor
open Xunit

type ProgressEvent =
    | Started
    | Progress of int
    | Completed of string

let private sendAll (tck: Tck) (messages: obj list) =
    let self: IActorRef<obj> = typed tck.TestActor
    messages |> List.iter (fun m -> self <! m)

[<Fact>]
let ``expectMsg should return received message even if it is the default value`` () : unit =
    testDefault
    <| fun tck ->
        sendAll tck [ box 0; box false; box 42 ]

        expectMsg tck 0 |> equals 0
        expectMsgWithin tck (TimeSpan.FromSeconds 3.) false |> equals false
        expectMsg tck 42 |> equals 42

[<Fact>]
let ``expectMsgFilter should return received message even if it is the default value`` () : unit =
    testDefault
    <| fun tck ->
        sendAll tck [ box 0; box (Progress 5) ]

        expectMsgFilter tck (fun (n: int) -> n = 0) |> equals 0

        expectMsgFilterWithin tck (TimeSpan.FromSeconds 3.) (function
            | Progress n -> n > 0
            | _ -> false)
        |> equals (Progress 5)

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
let ``fishForMessageWithin should fail when no message matches within timeout`` () : unit =
    testDefault
    <| fun tck ->
        sendAll tck [ box Started; box (Progress 10) ]

        Assert.ThrowsAny<exn>(fun () ->
            fishForMessageWithin tck (TimeSpan.FromMilliseconds 300.) (function
                | Completed _ -> true
                | _ -> false)
            |> ignore)
        |> ignore

[<Fact>]
let ``fishForMessageWithin should return matching message received within timeout`` () : unit =
    testDefault
    <| fun tck ->
        sendAll tck [ box Started; box (Completed "ok") ]

        fishForMessageWithin tck (TimeSpan.FromSeconds 3.) (function
            | Completed _ -> true
            | _ -> false)
        |> equals (Completed "ok")

[<Fact>]
let ``receiveOne should return Some message when a message is received`` () : unit =
    testDefault
    <| fun tck ->
        sendAll tck [ box 0; box (Progress 5) ]

        receiveOne tck |> equals (Some 0)
        receiveOneWithin tck (TimeSpan.FromSeconds 3.) |> equals (Some(Progress 5))

[<Fact>]
let ``receiveOneWithin should return None on timeout`` () : unit =
    testDefault
    <| fun tck ->
        receiveOneWithin tck (TimeSpan.FromMilliseconds 300.) |> equals (None: int option)
        receiveOneWithin tck (TimeSpan.FromMilliseconds 300.) |> equals (None: ProgressEvent option)

[<Fact>]
let ``receiveOne should throw InvalidCastException when message has a different type`` () : unit =
    testDefault
    <| fun tck ->
        sendAll tck [ box "text" ]

        Assert.Throws<InvalidCastException>(fun () -> receiveOne tck |> (fun (_: int option) -> ()))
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
let ``fishForMessageChooseWithin should fail when no message matches within timeout`` () : unit =
    testDefault
    <| fun tck ->
        sendAll tck [ box Started; box (Progress 10) ]

        Assert.ThrowsAny<exn>(fun () ->
            fishForMessageChooseWithin tck (TimeSpan.FromMilliseconds 300.) (function
                | Completed result -> Some result
                | _ -> None)
            |> ignore)
        |> ignore

[<Fact>]
let ``fishForMessageChooseWithin should return value extracted within timeout`` () : unit =
    testDefault
    <| fun tck ->
        sendAll tck [ box Started; box (Progress 75) ]

        fishForMessageChooseWithin tck (TimeSpan.FromSeconds 3.) (function
            | Progress n -> Some n
            | _ -> None)
        |> equals 75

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

        let terminated = expectTerminatedWithin tck (TimeSpan.FromSeconds 3.) aref
        terminated.ActorRef |> equals (untyped aref)

[<Fact>]
let ``expectTerminatedWithin should fail when actor is not terminated within timeout`` () : unit =
    testDefault
    <| fun tck ->
        let aref = spawnAnonymous tck (props Behaviors.ignore)
        monitor tck aref

        Assert.ThrowsAny<exn>(fun () ->
            expectTerminatedWithin tck (TimeSpan.FromMilliseconds 300.) aref |> ignore)
        |> ignore
