; Skyshards Quest Markers
; Copyright (C) 2026 LINDECKER Charles
;
; This program is free software: you can redistribute it and/or modify it under the terms of the GNU General
; Public License as published by the Free Software Foundation, either version 3 of the License, or (at your
; option) any later version. This program is distributed in the hope that it will be useful, but WITHOUT ANY
; WARRANTY; without even the implied warranty of MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE. See the
; GNU General Public License for more details: <https://www.gnu.org/licenses/>.

Scriptname SkyshardsQM_Config extends SKI_ConfigBase
{SkyUI configuration menu: turns the markers on or off, restores those of the hold quests started before the install and shows their state.}

; Optional: without SkyUI this script does not bind, the markers stay on and SkyshardsQM_Sync still restores them on
; each load. OnInit is left to SKI_ConfigBase, which registers the menu. The on/off choice lives in SkyshardsQM_Sync,
; on by default: no menu version update is needed for saves made with version 1 of this page.
;
; SkyUI shows the page only once OnPageReset returns, and native calls on forms may each wait for the next frame: the
; page only reads the values SkyshardsQM_Sync computes outside the menu, and never walks the Skyshards itself.

SkyshardsQM_Sync Property Sync Auto

Int showOption
Int refreshOption

Int Function GetVersion()
	Return 2
EndFunction

Event OnConfigInit()
	ModName = "Skyshards Quest Markers"
EndEvent

Event OnPageReset(String a_page)
	SetCursorFillMode(TOP_TO_BOTTOM)
	AddHeaderOption("Quest markers")
	Bool shown = Sync.MarkersShown()
	showOption = AddToggleOption("Show quest markers", shown)
	If shown || Sync.InstalledSkyshardsCheck() < 0
		refreshOption = AddTextOption("Refresh quest markers", MarkersStateLabel())
	Else
		refreshOption = AddTextOption("Refresh quest markers", "Off", OPTION_FLAG_DISABLED)
	EndIf
	AddEmptyOption()
	AddHeaderOption("Installation")
	AddTextOption("Quest system", Sync.QuestSystemName(), OPTION_FLAG_DISABLED)
	AddTextOption("Built for", Sync.BuiltFor, OPTION_FLAG_DISABLED)
	AddTextOption("Version", Sync.Version(), OPTION_FLAG_DISABLED)

	SetCursorPosition(1)
	AddHeaderOption("Hold quests")
	String[] names = Sync.HoldNames
	String[] statuses = Sync.HoldStatuses(False)
	Int i = 0
	While i < names.Length && i < statuses.Length
		AddTextOption(names[i], statuses[i], OPTION_FLAG_DISABLED)
		i += 1
	EndWhile
EndEvent

Event OnOptionHighlight(Int a_option)
	If a_option == showOption
		SetInfoText("Shows a map and compass marker on each Skyshard still to find in the started hold quests. Turn it off to search with the riddles alone. Applied when you close the menu, and saved with your game.")
	ElseIf a_option == refreshOption
		SetInfoText("Adds the missing markers to the hold quests already started in this save, for example after installing Skyshards Quest Markers mid-playthrough. This also runs on its own a few seconds after a save is loaded.")
	EndIf
EndEvent

Event OnOptionDefault(Int a_option)
	If a_option == showOption && !Sync.MarkersShown()
		OnOptionSelect(showOption)
	EndIf
EndEvent

Event OnOptionSelect(Int a_option)
	If a_option == showOption
		Bool show = !Sync.MarkersShown()
		SetToggleOptionValue(showOption, show)
		If Sync.ShowMarkers(show) < 0
			ShowMessage(WrongFileMessage(), False, "OK")
		EndIf
		ForcePageReset()
	ElseIf a_option == refreshOption
		SetTextOptionValue(refreshOption, "Working...")
		ShowMessage(RestoreMarkers(), False, "OK")
		ForcePageReset()
	EndIf
EndEvent

String Function MarkersStateLabel()
	Int check = Sync.InstalledSkyshardsCheck()
	If check < 0
		Return "Wrong file"
	EndIf

	Int missing = Sync.MissingMarkers()
	If check == 0 || missing < 0
		Return Sync.PendingLabel()
	ElseIf missing == 0
		Return "Up to date"
	EndIf
	Return "" + missing + " missing"
EndFunction

String Function RestoreMarkers()
	Int restored = Sync.Refresh(False)
	If restored < 0
		Return WrongFileMessage()
	ElseIf !Sync.IsFullQuestSystem()
		Return "Skyshards uses its Lite quest system: hold quests and their markers only exist in Full mode. Switch to Full mode with the Skyshards configuration book."
	ElseIf restored > 0
		Return Sync.MarkerCount(restored) + " restored."
	ElseIf Sync.RunningHoldQuests() == 0
		Return "No hold quest has started yet. A hold quest and its markers appear when you absorb the first Skyshard of that hold."
	EndIf
	Return "All quest markers are already in place."
EndFunction

String Function WrongFileMessage()
	Return "This file was built for " + Sync.BuiltFor + ". Install the Skyshards Quest Markers file that matches your Skyshards.esp."
EndFunction
