; Skyshards Quest Markers
; Copyright (C) 2026 LINDECKER Charles
;
; This program is free software: you can redistribute it and/or modify it under the terms of the GNU General
; Public License as published by the Free Software Foundation, either version 3 of the License, or (at your
; option) any later version. This program is distributed in the hope that it will be useful, but WITHOUT ANY
; WARRANTY; without even the implied warranty of MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE. See the
; GNU General Public License for more details: <https://www.gnu.org/licenses/>.

Scriptname SkyshardsQM_Sync extends Quest
{Restores the quest markers of the Skyshards hold quests that were already running when the patch was installed.}

; The engine fills forced aliases only when a quest starts: a hold quest started before the patch was installed
; keeps empty marker aliases, hence no marker, until it restarts. This script fills them in place, a few seconds
; after the patch is installed and after every save load (SkyshardsQM_PlayerAlias), and on demand from the MCM.
;
; Every property is set by the patcher. Shards, ShardHolds, AliasIds and ObjectiveIndexes are parallel arrays:
; one entry per Skyshard, giving its reference, the index of its hold quest in HoldQuests, the ID of the marker
; alias added to that quest and the index of the objective whose riddle describes it.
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
String Property ModVersion Auto

; Whether the properties match the Skyshards.esp loaded: 0 not checked since the last load, 1 yes, -1 no.
Int installedSkyshards

Event OnInit()
	RegisterForSingleUpdate(5.0)
EndEvent

; Called by SkyshardsQM_PlayerAlias on every save load: the load order may differ from the one of the save.
Function OnGameLoaded()
	installedSkyshards = 0
	RegisterForSingleUpdate(5.0)
EndFunction

Event OnUpdate()
	Refresh(True)
EndEvent

; Fills the empty marker alias of every Skyshard still to find in a running hold quest. Returns the number of
; markers restored, or -1 when this file was built for another Skyshards.esp.
Int Function Refresh(Bool abNotify)
	If !IsBuiltForInstalledSkyshards()
		If abNotify
			Debug.Notification("Skyshards Quest Markers: this file is for " + BuiltFor + ". Install the file that matches your Skyshards.")
		EndIf
		Return -1
	EndIf

	Int restored = Scan(True)
	If abNotify && restored > 0
		Debug.Notification("Skyshards Quest Markers: " + MarkerCount(restored) + " restored.")
	EndIf
	Return restored
EndFunction

; Number of Skyshards still to find in a running hold quest whose marker alias is empty.
Int Function MissingMarkers()
	Return Scan(False)
EndFunction

; Counts the Skyshards still to find in the running hold quests whose marker alias is empty and, when abRestore,
; fills those aliases.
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
						If abRestore
							marker.ForceRefTo(Shards[i])
						EndIf
						unmarked += 1
					EndIf
				EndIf
				i += 1
			EndWhile
		EndIf
		hold += 1
	EndWhile
	Return unmarked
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
