; Skyshards Quest Markers
; Copyright (C) 2026 LINDECKER Charles
;
; This program is free software: you can redistribute it and/or modify it under the terms of the GNU General
; Public License as published by the Free Software Foundation, either version 3 of the License, or (at your
; option) any later version. This program is distributed in the hope that it will be useful, but WITHOUT ANY
; WARRANTY; without even the implied warranty of MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE. See the
; GNU General Public License for more details: <https://www.gnu.org/licenses/>.

Scriptname SkyshardsQM_Sync extends Quest
{Restores the quest markers of the Skyshards hold quests that were already running when the patch was installed, and hides them all when the player turns them off in the MCM.}

; The engine fills forced aliases only when a quest starts: a hold quest started before the patch was installed
; keeps empty marker aliases, hence no marker, until it restarts. This script fills them in place, a few seconds
; after the patch is installed and after every save load (SkyshardsQM_PlayerAlias), and on demand from the MCM.
;
; Markers turned off in the MCM: the marker aliases of the running hold quests are emptied. The engine fills them
; all again whenever a hold quest (re)starts (first Skyshard absorbed in a hold, Skyshards switched back to its Full
; system), and no event reports a quest start without a script on the hold quests, whose records the patch only
; extends with aliases and targets. A single update therefore polls them every few seconds, only while the markers
; are off and a hold quest may still (re)start.
;
; Every property but MarkersHidden is set by the patcher. Shards, ShardHolds, AliasIds and ObjectiveIndexes are
; parallel arrays: one entry per Skyshard, giving its reference, the index of its hold quest in HoldQuests, the ID of
; the marker alias added to that quest and the index of the objective whose riddle describes it. A save keeps the
; values it first got: they must stay the same from one release to the next, so the version lives in Version().
;
; Native calls on forms may wait for the next frame: scans query each hold quest once and only look at the
; aliases of the Skyshards still to find in the running ones.

Quest[] Property HoldQuests Auto
String[] Property HoldNames Auto
ObjectReference[] Property Shards Auto
Int[] Property ShardHolds Auto
Int[] Property AliasIds Auto
Int[] Property ObjectiveIndexes Auto
Activator Property SkyshardBase Auto
GlobalVariable Property QuestSystem Auto
String Property BuiltFor Auto

; Set from the MCM and kept in the save. False by default: saves made before 1.1.0 and games without SkyUI keep
; their markers. A property, not a variable, so that a save left with the markers off after SkyUI was removed can
; turn them back on from the console: setpqv SkyshardsQM_SyncQuest MarkersHidden 0
Bool Property MarkersHidden Auto Hidden

; Whether the properties match the Skyshards.esp loaded: 0 not checked since the last load, 1 yes, -1 no.
Int installedSkyshards

; The first pass after a load, markers off, empties every marker alias instead of only those of the restarted hold
; quests: whatever a previous pass missed is caught at the next load.
Bool clearAllPending

Event OnInit()
	RegisterForSingleUpdate(5.0)
EndEvent

; Called by SkyshardsQM_PlayerAlias on every save load: the load order may differ from the one of the save.
Function OnGameLoaded()
	installedSkyshards = 0
	clearAllPending = True
	RegisterForSingleUpdate(5.0)
EndFunction

; Version of the patch, checked against PatchSettings.Version by the build.
String Function Version()
	Return "1.1.0"
EndFunction

Event OnUpdate()
	If MarkersHidden && IsBuiltForInstalledSkyshards()
		Bool restartedOnly = !clearAllPending
		clearAllPending = False
		If ClearMarkers(restartedOnly) && MarkersHidden
			RegisterForSingleUpdate(HiddenPollSeconds())
		EndIf
	Else
		Refresh(True)
	EndIf
EndEvent

; Delay between two checks for a hold quest (re)started while the markers are off: its markers show until then.
Float Function HiddenPollSeconds()
	Return 2.0
EndFunction

Bool Function MarkersShown()
	Return !MarkersHidden
EndFunction

; Turns the markers of the hold quests on or off (MCM). On: the markers of the Skyshards still to find come back at
; once, and the pending poll is dropped (the scan below does what it would do). Off: they are removed at once, and
; from the hold quests that start later within seconds. Returns the number of markers restored, or -1 when this file
; was built for another Skyshards.esp: the choice is kept, nothing changes.
Int Function ShowMarkers(Bool abShow)
	MarkersHidden = !abShow
	If !IsBuiltForInstalledSkyshards()
		Return -1
	ElseIf abShow
		UnregisterForUpdate()
		Return Scan(True)
	EndIf
	clearAllPending = False
	If ClearMarkers(False) && MarkersHidden
		RegisterForSingleUpdate(HiddenPollSeconds())
	EndIf
	Return 0
EndFunction

; Fills the empty marker alias of every Skyshard still to find in a running hold quest. Returns the number of
; markers restored, or -1 when this file was built for another Skyshards.esp. Restores nothing while the markers
; are off.
Int Function Refresh(Bool abNotify)
	If !IsBuiltForInstalledSkyshards()
		If abNotify
			Debug.Notification("Skyshards Quest Markers: this file is for " + BuiltFor + ". Install the file that matches your Skyshards.")
		EndIf
		Return -1
	ElseIf MarkersHidden
		Return 0
	EndIf

	Int restored = Scan(True)
	If abNotify && restored > 0 && !MarkersHidden
		Debug.Notification("Skyshards Quest Markers: " + MarkerCount(restored) + " restored.")
	EndIf
	Return restored
EndFunction

; Number of Skyshards still to find in a running hold quest whose marker alias is empty.
Int Function MissingMarkers()
	Return Scan(False)
EndFunction

; Counts the Skyshards still to find in the running hold quests whose marker alias is empty or, when abRestore,
; fills those aliases and counts the fills. The flag is read again before each fill: native calls yield, and the
; player may turn the markers off in the meantime.
Int Function Scan(Bool abRestore)
	Int unmarked = 0
	Int hold = 0
	While hold < HoldQuests.Length
		Quest holdQuest = HoldQuests[hold]
		If holdQuest && holdQuest.IsRunning()
			Int i = 0
			While i < Shards.Length
				If ShardHolds[i] == hold && Shards[i] && !holdQuest.IsObjectiveCompleted(ObjectiveIndexes[i])
					ReferenceAlias marker = holdQuest.GetAlias(AliasIds[i]) As ReferenceAlias
					If marker && !marker.GetReference()
						If !abRestore
							unmarked += 1
						ElseIf !MarkersHidden
							marker.ForceRefTo(Shards[i])
							unmarked += 1
						EndIf
					EndIf
				EndIf
				i += 1
			EndWhile
		EndIf
		hold += 1
	EndWhile
	Return unmarked
EndFunction

; Empties every marker alias of the running hold quests, absorbed Skyshards included. When abRestartedOnly, only in
; the hold quests whose aliases the engine filled again since the last pass. Original Skyshards aliases are never
; touched: only the AliasIds added by the patch are read. Stops as soon as the markers are turned back on. Returns
; whether a hold quest may still (re)start and fill its aliases: False once every hold quest is finished for good.
Bool Function ClearMarkers(Bool abRestartedOnly)
	Bool startable = False
	Int hold = 0
	While hold < HoldQuests.Length && MarkersHidden
		Quest holdQuest = HoldQuests[hold]
		Bool running = holdQuest && holdQuest.IsRunning()
		If holdQuest && !running && !IsFinished(holdQuest)
			startable = True
		EndIf
		If running && (!abRestartedOnly || IsMarked(holdQuest, hold))
			Int i = 0
			While i < Shards.Length && MarkersHidden
				If ShardHolds[i] == hold
					ReferenceAlias marker = holdQuest.GetAlias(AliasIds[i]) As ReferenceAlias
					If marker && MarkersHidden
						marker.Clear()
					EndIf
				EndIf
				i += 1
			EndWhile
		EndIf
		If running
			startable = True
		EndIf
		hold += 1
	EndWhile
	Return startable
EndFunction

; A hold quest Skyshards completed because all its Skyshards were absorbed never starts again. Stage 500 marks a
; quest stopped by the Lite system ("Not tracked"): it restarts when Skyshards goes back to Full.
Bool Function IsFinished(Quest akHoldQuest)
	Return akHoldQuest.IsCompleted() && !akHoldQuest.GetStageDone(500)
EndFunction

; Whether the engine filled the marker aliases of a running hold quest. A quest start fills all of them, disabled
; (absorbed) Skyshards included, and ClearMarkers empties all of them: the aliases of the first two Skyshards of the
; hold that exist tell for the whole quest, for at most two alias reads per hold. Two, so that a reference the engine
; cannot fill (deleted by another mod) does not hide a restart.
Bool Function IsMarked(Quest akHoldQuest, Int aiHold)
	Int sentinels = 0
	Int i = 0
	While i < Shards.Length && sentinels < 2
		If ShardHolds[i] == aiHold && Shards[i]
			ReferenceAlias marker = akHoldQuest.GetAlias(AliasIds[i]) As ReferenceAlias
			If marker && marker.GetReference()
				Return True
			EndIf
			sentinels += 1
		EndIf
		i += 1
	EndWhile
	Return False
EndFunction

; The file built for the other Skyshards.esp variant points at FormIDs that resolve to nothing or to unrelated
; forms there. Skyshards removed by another mod resolve to None and are ignored. Checked once per load.
Bool Function IsBuiltForInstalledSkyshards()
	If installedSkyshards == 0
		If MatchesInstalledSkyshards()
			installedSkyshards = 1
		Else
			installedSkyshards = -1
		EndIf
	EndIf
	Return installedSkyshards > 0
EndFunction

Bool Function MatchesInstalledSkyshards()
	If !SkyshardBase || !QuestSystem || HoldQuests.Length == 0 || HoldNames.Length != HoldQuests.Length
		Return False
	EndIf

	Int i = 0
	While i < HoldQuests.Length
		If !HoldQuests[i]
			Return False
		EndIf
		i += 1
	EndWhile

	Int placed = 0
	i = 0
	While i < Shards.Length
		If Shards[i]
			If Shards[i].GetBaseObject() != SkyshardBase
				Return False
			EndIf
			placed += 1
		EndIf
		i += 1
	EndWhile
	Return placed > 0
EndFunction

Int Function RunningHoldQuests()
	Int running = 0
	Int i = 0
	While i < HoldQuests.Length
		If HoldQuests[i] && HoldQuests[i].IsRunning()
			running += 1
		EndIf
		i += 1
	EndWhile
	Return running
EndFunction

Bool Function IsFullQuestSystem()
	Return QuestSystem && QuestSystem.GetValueInt() == 1
EndFunction

String Function QuestSystemName()
	If !QuestSystem
		Return "Unknown"
	ElseIf IsFullQuestSystem()
		Return "Full"
	EndIf
	Return "Lite"
EndFunction

; State of hold aiHold as shown in the MCM. Skyshards sets stage 500 on the hold quests it stops when switching to
; its Lite system.
String Function HoldStatus(Int aiHold)
	Quest holdQuest = HoldQuests[aiHold]
	If !holdQuest
		Return "Unavailable"
	ElseIf holdQuest.IsRunning()
		Int toFind = 0
		Int i = 0
		While i < Shards.Length
			If ShardHolds[i] == aiHold && !holdQuest.IsObjectiveCompleted(ObjectiveIndexes[i])
				toFind += 1
			EndIf
			i += 1
		EndWhile
		Return "" + toFind + " to find"
	ElseIf holdQuest.IsCompleted()
		If holdQuest.GetStageDone(500)
			Return "Not tracked"
		EndIf
		Return "Completed"
	EndIf
	Return "Not started"
EndFunction

String Function MarkerCount(Int aiCount)
	If aiCount == 1
		Return "1 quest marker"
	EndIf
	Return "" + aiCount + " quest markers"
EndFunction
