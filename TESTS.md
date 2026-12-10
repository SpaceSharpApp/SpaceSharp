# Tests

Every automated test in SpaceSharp, with what it checks. The tests are in `SpaceSharp.Tests` and run with `dotnet test`.

This file is kept complete by a test of its own: `TestsDocumentTests` fails when a test has no line here, or when a line here names a test that no longer exists. So a new test needs a line in this file, under its class, in the same change.

## How the tests are written

These are the rules the tests follow. They came out of a review of every test, and a new test should follow them too.

- **One behavior per test, and the name says it.** A test's name is a sentence about the app ("a hard link's size is counted once under its first name"), so a failure names what broke. A test that checks two unrelated things is two tests.
- **Exact answers.** Where the input is fixed, the test states the exact result and says in a comment how it is worked out. "More than zero" and "contains" are for cases where the exact value really is not known in advance.
- **Both sides of a limit.** A rule with a threshold is tested just below it and just at or above it, as a row each.
- **Nothing passes by looking at nothing.** A test that walks a list (the keyboard layouts, the language files, the built-in palettes) first makes sure the list is there. A test that only says something is absent also says what is present.
- **The same answer on every PC.** Tests build their own trees in memory with `TestTree` and their own files under the temp folder, and do not read the developer's settings, saved palettes or achievements. Where the app uses the clock, the test measures its dates from now.
- **English and decimal points.** `TestCulture` pins the run to the invariant culture, so expected text does not depend on the Windows language. Tests about other languages set the culture themselves and put it back.

A few helpers are shared. `TestTree` builds folders and files in memory and sums them up. `MftImage` builds a small NTFS volume in memory, with real file records, for the file-table scanner. `TestCulture` pins the culture as described above.

## The classes

| Area | Classes |
|---|---|
| The tree and the map | `FsNodeTests`, `SquarifyTests`, `LayoutRectTests`, `GroupingTests`, `FolderTreeTests`, `TreeColumnsTests`, `MiddleEllipsisTests`, `CrumbTrailTests`, `LabelWrapTests`, `HoverFactsTests`, `PathLoopsTests` |
| Scanning | `MftScannerTests`, `LiveTreeTests`, `NamePatternsTests`, `ScanCardDockTests`, `SystemVolumesTests`, `DriftingBoxesTests`, `DotLatticeTests` |
| Saved scans and comparing | `ScanFileTests`, `ScanCompareTests`, `ScanSwitchTests`, `ChangeDigestTests`, `ScanHistoryTests`, `ScanArchiveTests` |
| The filter | `FilterSpecTests`, `FileFilterTests`, `FileTypesTests` |
| Insights, Statistics and Inspect | `DriveInsightsTests`, `ExtraInsightsTests`, `StatisticsTests`, `InspectSummaryTests`, `DriveGaugeTests` |
| Duplicates and empty folders | `DuplicateFinderTests`, `DuplicateGroupTests`, `EmptyFoldersTests` |
| Deleting | `BasketTests`, `SystemProtectionTests` |
| Notes | `NoteBookTests` |
| Export | `TableExportTests`, `SizeFormatterTests` |
| The drive report | `DriveReportTextTests`, `DriveReportBuilderTests`, `DriveReportLayoutTests`, `ReportPdfTests` |
| Colors and palettes | `PaletteTests`, `PaletteDraftTests`, `PaletteRecipeTests`, `ColorTextTests`, `ColorVisionTests` |
| Languages | `StringsTests`, `LocalizationTests`, `KeyboardLayoutsTests` |
| The app around it | `FacetIconsTests`, `CommandLineTests`, `AppSettingsTests`, `RetiredSettingsTests`, `UiLooksTests`, `AuditPlanTests`, `VsCodeLocatorTests`, `VsCodeExtensionsTests`, `FileSpreadTests`, `AchievementsTests`, `AchievementMapTests`, `SupporterKeyTests`, `WhatsNewTests`, `MockSystemTests`, `FailuresTests` |
| This document | `TestsDocumentTests` |

## AchievementMapTests

The map the locked achievements are drawn as in the Achievements window (`AchievementMap` in Core): which frame each one is in and how frames and boxes are arranged.

- `EveryAchievementHasAGroupAndAWeightFromTwoToFive`: Every achievement has a group and a weight from 2 to 5, so a new achievement cannot be forgotten on the map.
- `AnAchievementIsInTheGroupItIsAbout`: One achievement of each group is in that group: Spring Cleaning between two scans, Night Shift under scanning, Whale among the finds, Housekeeper under cleaning up, Painter around the app, Collector last.
- `CollectorIsAloneInItsGroupAndAsHeavyAsAnyOther`: Collector is the only one in the last group and has the highest weight, 5.
- `WithEverythingLockedTheMapHasThreeRowsOfOneTwoAndThreeFrames`: With all locked the map has three rows with one, two and three frames, in the order between scans, scanning, finds, cleaning up, around the app, last.
- `EveryLockedAchievementIsDrawnOnceInItsOwnGroupsFrame`: Each locked achievement has exactly one box, and it is in its own group's frame.
- `ARepeatedAchievementIsDrawnOnce`: An achievement passed twice gets one box.
- `TheMoreFramesShareARowTheFewerBoxesSitSideBySide`: A frame alone in its row has up to three boxes side by side, one of two frames has two, one of three has one, so a name always has room.
- `NoRowOfBoxesIsWiderThanItsFrameAllowsAndNoneIsEmpty`: No row of boxes holds more than its frame allows, and none is empty.
- `BoxesRunHeaviestFirstThenInDeclaredOrder`: The five about two scans come out as Spring Cleaning, Breathing Room, Nothing Happened, Archaeologist, Plot Twist, three in the first row and two in the second: heaviest first, ties in the order they are declared.
- `AGroupWithNothingLockedHasNoFrameAndTheOthersGetItsRoom`: A group with nothing locked has no frame; the one group left in the last row gets the row to itself and three boxes across.
- `WithNothingLockedThereIsNoMap`: With nothing locked there are no rows at all.

## AchievementsTests

The achievement store, and the judging of a scan, a duplicate search and a comparison (`Achievements` in Core). Each rule has its own test, on both sides of its limit.

- `UnlockingIsOnceAndRaisesTheEvent`: Unlocking an achievement returns true the first time and false after, and the event that drives the toast is raised once.
- `CollectorUnlocksWithTheLastOtherOneAndNotBefore`: Collector is still locked when all but one of the others are unlocked, and unlocks by itself with the last one.
- `TheStoreRoundTripsThroughItsFile`: Unlocks and counters written to the JSON file are there when it is loaded again, and counter names ignore case.
- `ADamagedFileStartsOverAndIsWrittenAfresh`: A file that is not valid JSON gives an empty store without an error, and the next unlock replaces it with a good file.
- `AnUnremarkableScanEarnsNothing`: An ordinary scan of an ordinary drive earns no achievement, so the tests below are not passing by accident.
- `SpeedrunIsAFileTableScanOfADriveInUnderFiveSeconds`: 4.9 seconds earns Speedrun and exactly 5 does not.
- `SpeedrunNeedsADriveAndTheFileTable`: A fast scan of a folder, or a fast folder walk, is not a Speedrun.
- `LongWayRoundIsWalkingADriveWhoseFileTableCouldHaveBeenRead`: Earned only for a drive, walked folder by folder, when the file table was available.
- `NightShiftIsAScanStartedFromTwoToFiveInTheMorning`: 02:00 through 04:59 count; 01:59 and 05:00 do not.
- `EncyclopediaIsMoreThanAMillionFiles`: 1,000,001 files earn it and 1,000,000 do not.
- `TerabyteClubIsADriveOfATerabyteOrMore`: Exactly one terabyte counts and one byte less does not.
- `TerabyteClubIsNotForAFolder`: A folder scan never earns it, whatever the drive's size.
- `FullHouseIsADriveWithOnePercentOrLessFree`: Exactly one percent free counts and one byte more does not.
- `FullHouseNeedsAKnownDrive`: A drive of unknown size, or a folder scan, is never a Full House.
- `DeepDiveIsAFolderMoreThanTwentyLevelsDown`: A folder 21 levels below the root earns it and one 20 levels down does not.
- `HoarderIsMoreThanTenThousandFilesInOneFolder`: 10,001 files in one folder earn it, 10,000 do not, and a subfolder is not counted as a file.
- `WhaleIsOneFileOverAHundredGigabytes`: A file of 100 GB and one byte earns it and one of exactly 100 GB does not.
- `HallOfMirrorsIsHardLinksSavingMoreThanTenGigabytes`: The savings of several hard links are added up, and must be over 10 GB.
- `DustIsAFileUntouchedForOverTenYears`: A file written ten years and a day ago earns it and one a day short of ten years does not.
- `DustIgnoresDatesThatAreNotRealDates`: A zeroed timestamp, one from 1980 or earlier, or no timestamp at all does not count as an old file.
- `TwinsIsMoreThanAGigabyteOfExtraCopies`: The extra copies (every copy but one) must add up to more than a gigabyte.
- `SpringCleaningIsMoreThanFiftyGigabytesFreed`: The scan root must hold more than 50 GB less than at the earlier scan.
- `BreathingRoomIsGoingFromUnderTenPercentFreeToOverTwentyFive`: Exactly 10% free before, or exactly 25% free after, is not enough.
- `BreathingRoomNeedsAKnownDrive`: Without the drive's size it is never earned.
- `NothingHappenedIsAWeekApartWithUnderAMegabyteOfChange`: Needs seven days between the scans and under a megabyte of change; files that are gone count as change.
- `PlotTwistIsADifferentBiggestTopFolderThanLastTime`: Earned when the largest top folder is a different one now, and not when it is the same one grown or shrunk.
- `AComparisonWithoutEarlierSizesJudgesOnlyTheDrive`: When the nodes carry no earlier sizes, none of the rules that need them fire.

## AppSettingsTests

Settings read from an older version's file and brought forward (`AppSettings` in Core).

- `TheRetiredColorBlindPalettesBecomeTheColorVisionSetting`: A settings file naming one of the two removed "Color-blind safe" palettes gets the default palette and Color vision set to Deutan; a Color vision choice already made is kept, the other theme's palette is left alone, and a file without a retired palette is not changed.

## AuditPlanTests

What one run of the layout audit covers (`AuditPlan` in Core).

- `A_normal_run_poses_only_the_direction_the_language_is_read_in`: An ordinary audit poses the screens left to right for a left-to-right language and right to left for a right-to-left one, and not both.
- `A_thorough_run_poses_both_directions_whatever_the_language`: With `--thorough` every screen is posed both ways, left to right first.
- `A_normal_run_waits_briefly_and_a_thorough_one_in_full`: An ordinary run waits at most 40 milliseconds for a screen to settle (a shorter wait is kept as asked); a thorough run waits the full time asked.

## BasketTests

The basket that collects items before anything is deleted (`Basket` in Core). The tree is `C:\` with a Games folder (a 100-byte save and a 900-byte film that takes 1024 on disk) and a Windows folder with one file.

- `ItemsGoInOnceAndInOrder`: Two items go in in the order given; adding one of them again adds nothing and is counted as already there, and only the add that changed the basket reports a change.
- `WhatTheSystemNeedsIsRefused`: A file under Windows is refused and named in the result, while the ordinary file added with it goes in.
- `TheScanItselfAndMergedBoxesAreLeftOutWithoutARefusal`: The root of the scan and a merged "2 files" box are skipped silently: not added, not counted as refused, and no change is reported.
- `AFolderTakesThePlaceOfItsContents`: Adding a folder removes the items inside it that were already in the basket; an item inside it added later counts as already there, and the basket holds everything under the folder and nothing outside it.
- `TheTotalFollowsTheMeasure`: The total is 1000 bytes by file size and 1124 by size on disk.
- `RemovingAndEmptyingReportAChange`: Removing an item reports a change once and removing it again does nothing; emptying reports once and emptying an empty basket does nothing.
- `WhatLeftTheTreeLeavesTheBasket`: After an item is removed from the tree, pruning against the scan drops it from the basket and keeps the rest.
- `AnotherScanOrNoScanEmptiesTheBasket`: Pruning against a different scan, or against no scan at all, drops every item and says how many.
- `PruningThatDropsNothingReportsNoChange`: When every item is still in the tree, pruning drops nothing, keeps the items and reports no change.

## ChangeDigestTests

The summary the Changes view opens with (`ChangeDigest` in Core): the few folders and files that explain what grew and what left, checked on the six sample places.

- `TheListsAndWhatTheyLeaveOutAddUpToTheTotals`: On each side the listed items plus the rest come to exactly the total that grew or shrank, and the rest is never negative.
- `EachListIsLargestFirstAndNoLongerThanAsked`: A list has at most as many items as asked for, sorted by the size of the change, all of one sign.
- `TheDriveItselfAndItsFreeSpaceAreNeverAnAnswer`: No item is the scan root or the free-space box, and each is either a node of the scan or a gone item, never both.
- `NoAnswerIsInsideAnotherOnTheSameList`: Two items on one list are never a folder and something inside it, so no change is counted twice.
- `ADeletedFileDoesNotHideTheGrowthNextToIt`: On a drive that is smaller than yesterday on balance, the list of what grew is still filled.
- `AGoneItemIsNamedWithTheFolderItWasIn`: A deleted file is listed as a gone item with the folder it used to be in and one gone file.
- `AnAnswerGoesBelowTheTopLevelWhenOneThingExplainsIt`: At least one item is deeper than the drive's top-level folders.
- `AFileSaysWhetherItIsNewOrGrew`: A file on the grew list counts as exactly one new file or one file that grew, matching whether it had an earlier size.
- `TheFilesThatDidNotChangeAreCounted`: The count of unchanged files equals the files whose size is the same in both scans.

## ColorTextTests

Colors as text in the settings file (`ColorText` in the app).

- `ParsesSixDigitHex`: `#RRGGBB` is read in either case and with spaces around it.
- `FallsBackOnJunk`: Null, empty text, a word and a hex number that is too short give the fallback color.
- `IsHexAcceptsOnlyTheSettingsForm`: Only `#` and six hex digits pass; three digits, eight digits and no `#` do not.
- `FormatRoundTrips`: A color is written as `#RRGGBB` and reads back as the same color.

## ColorVisionTests

The Color vision setting (`ColorVision` in Core): what a viewer with a color deficiency sees, and how a palette is moved so its colors stay apart for them.

- `ASettingsValueNamesAMode`: "Protan", "Deutan" and "Tritan" are read in any case; anything else, null included, is Off.
- `OffChangesNothing`: With the setting off, a color comes back as it went in from both the adjustment and the simulation.
- `SimulateShowsWhatTheViewerSees`: A red, a green and a blue are simulated for each deficiency. The expected colors were worked out apart from the app, from the published matrices (Machado, Oliveira and Fernandes, 2009) applied in linear light, so this checks the math itself.
- `TheAdjustmentKeepsOneChannelAndMovesTheOthers`: For the red-green deficiencies red stays and green and blue move; for the blue-yellow one blue stays and red and green move.
- `GreysStayAsTheyAre`: A grey of any lightness is not tinted by the adjustment.
- `TheClosestPairOfAPaletteNeverGetsWorse`: For three palettes and three deficiencies, the two colors that look most alike are no closer after the adjustment than before.
- `RedGreenAndBrownComeApartForTheCommonDeficiency`: For a green-weak viewer, Graphite's closest pair ends up more than three times further apart.
- `ASetIsLeftAloneWhenOff`: With the setting off a whole palette is returned unchanged.

## CommandLineTests

What the program makes of its arguments (`CommandLine` in Core).

- `NoArgumentsMeansNothing`: With no arguments every option is off or empty.
- `ABareFolderIsScannedAndABareScanFileIsOpened`: An existing folder becomes the path to scan and an existing `.sharpmap` file the file to open, and not the other way round.
- `ASaveFromBefore3IsStillOpened`: A file with the old `.sscan` extension, from 2.11 or earlier, is opened as a saved scan and not taken for something to scan.
- `ScanOpenAndCompareTakeTheNextArgument`: `--scan`, `--open` and `--compare` use the argument after them; the file after `--compare` is the baseline and is not also opened.
- `TheFirstBarePathOfEachKindWinsAndQuotesAreDropped`: Of two folders the first is scanned, and quotes around a path are removed.
- `UnknownFlagsMissingPathsAndFlagsWithoutAValueAreIgnored`: An unknown flag, a path that does not exist and a trailing `--scan` with nothing after it set nothing.
- `HelpIsAskedForInAnyOfItsSpellings`: `--help`, `-h`, `/?` and `--HELP` all ask for help.
- `NoElevateIsParsedAndListedInTheHelp`: `--no-elevate` is off unless given, is read, and is in the help text.
- `TheMockFlagIsParsedAndKeptOutOfTheHelp`: `--mock` is understood and is not in the help text, which does list `--scan`.
- `ASceneImpliesTheMockAndIsLowercased`: `--scene Start` gives the scene "start" and turns the pretend PC on.
- `AShotIsAFullPathAndDoesNotImplyTheMock`: `--shot` makes its path absolute and does not turn the pretend PC on by itself.
- `ASizeIsWidthTimesHeight`: `1600x900` is read with either case of the x, and 201 is the smallest side accepted.
- `ASizeThatIsNotTwoSidesOverTwoHundredIsIgnored`: One number, three numbers, words, or a side of 200 or less leaves the size unset.
- `RightToLeftAndLanguageAreParsed`: `--rtl` and `--lang nb` are read and do not turn the pretend PC on.
- `AnAuditImpliesTheMockAndItsReportPathIsOptional`: `--audit` takes a report path when one follows, takes none when a flag follows (which is then still read as a flag), and turns the pretend PC on.
- `ThoroughBelongsToTheAudit`: `--thorough` is off unless given, is read beside `--audit`, and does not swallow the audit itself.

## CrumbTrailTests

Which steps of a path the breadcrumbs in the status bar show (`CrumbTrail` in Core).

- `APathThatFitsIsShownWhole`: A path of one, three or four steps shows every step.
- `ALongerPathKeepsTheRootAGapAndTheLastThree`: A path of five steps shows the first, a gap and the last three, and so does one of nine.
- `TheLimitCanBeSet`: With a limit of three, seven steps show the first, a gap and the last two; six steps with a limit of six show all.
- `TheRootAndTheFolderOnScreenAreAlwaysShown`: A limit of two or less, even a negative one, still shows the first step, a gap and the last.
- `APathWithoutStepsShowsNothing`: Zero or fewer steps give nothing.

## DotLatticeTests

The dotted background shown during a file-table scan when the moving boxes are turned off (`DotLattice` in Core).

- `Dots_stay_inside_the_area`: For a 400 by 300 area there are dots, and every one lies inside it.
- `Every_second_row_is_shifted_half_a_step`: With a spacing of 40, dots in a row are 40 apart, rows are 20 apart, and each row starts 20 to the side of the one above.
- `A_wider_spacing_gives_fewer_dots`: Doubling the spacing gives fewer dots on the same area.
- `No_area_or_no_spacing_gives_no_dots`: A width, a height or a spacing of zero gives no dots and no error.

## DriftingBoxesTests

The boxes that drift and split in the map's place while a file-table scan has nothing to draw (`DriftingBoxes` in Core). These are checks of properties over a minute or two of frames at 60 a second, since the motion is random from a seed and has no single right picture.

- `The_boxes_fill_the_area_exactly_at_every_moment`: In every frame the boxes' areas add up to the whole area, no box has a negative side or an opacity outside 0 to 1, and none reaches outside the area.
- `A_box_never_goes_away_and_more_arrive`: Over two minutes the number of boxes never goes down from one frame to the next, and it ends more than five above where it started.
- `The_boxes_stop_arriving_at_a_limit_and_go_on_moving`: After two and a half minutes there are at most 36 boxes; over the next half minute the count stays the same and the boxes still move.
- `Boxes_fade_in_at_the_start_and_new_ones_fade_in_later`: Every box starts invisible; later on a new box is caught partly faded in, and at the end at least one is fully visible.
- `No_box_covers_much_more_or_less_area_from_one_frame_to_the_next`: No box's area changes by more than 1.5% of the whole area in one frame, so nothing jumps.
- `Boxes_arrive_one_at_a_time_at_uneven_intervals`: Over twenty seconds the count only ever goes up by one, at least twelve boxes arrive, and the longest wait between two is at least three times the shortest.
- `A_box_keeps_its_number_and_no_two_share_one`: Every box has a number of its own, and a number once given out is in the picture in every later frame.
- `A_settled_picture_is_fully_visible_and_the_same_for_the_same_seed`: The still picture, where nothing fades in, has every box fully visible and is identical for the same seed.

## DriveGaugeTests

The small cube on a drive tile, which grows with the used share (`DriveGauge` in Core).

- `AnEmptyDriveStillShowsACube`: At 0% used the cube has its smallest size, which is more than nothing.
- `AFullDriveFillsTheHollow`: At 100% used the cube has its full size.
- `TheCubeGrowsWithTheUsedShare`: The size rises with the share, and half full is exactly halfway between the smallest and the full size.
- `SharesOutsideTheRangeAreTakenAsTheNearerEnd`: A negative share or "not a number" is drawn as empty, and more than 100% or infinity as full.
- `TheLargestCubeFitsTheHollow`: The full size keeps the cube inside the hollow of the logo it is drawn in.

## DriveInsightsTests

The Insights figures (`DriveInsights` in Core): bytes by type and by month, what is safe to clear, what clearing would free, and whether the drive has changed since the scan.

- `ByTypeSumsEachCategoryLargestFirst`: Each file category gets its bytes, file count, largest file and extensions, and the categories come largest first.
- `ByTypeLeavesOutFilesOfNoBytes`: An empty file is not counted for its type, and a type with only empty files is not listed.
- `FilesOfTypeIncludesTheFoldersAboveThem`: The set to light up for a type holds its files and every folder leading to them, and no file of another type.
- `ByMonthPlacesFilesAndFoldsOlderOnesIntoTheFirstBar`: Each file's bytes land in the month it was last written, and anything older than the first bar is added to it.
- `MonthFilterBracketsTheMonthInWholeDays`: The filter behind a month's bar covers that month in whole days, rounded outward so no file of the month is lost.
- `TheOldestMonthsFilterHasNoLowerBound`: The first bar's filter only says "older than", since the bar holds everything older.
- `BandFilterUsesTheSameDayLimitsAsTheAgeBands`: The filter behind each Inspect age band uses 30, 365 and 1095 days, and a file one day inside each limit is sorted into that band.
- `CleanupFindsTheUsualSuspectsAndSkipsSmallOnes`: Windows.old, system files, Temp and old downloads are suggested with the right action, largest first; a cache too small to matter is not.
- `EndsWithMatchesSegmentsFromTheLeafAndNeverTheRoot`: A folder is matched by the end of its path, with `*` for one folder name, and the scan root never matches.
- `ProjectionMovesTheFreedBytesFromUsedToFree`: Clearing 50 GB moves it from used to free, and the shares follow.
- `ProjectionNeverFreesMoreThanTheDriveHolds`: Freeing more than is used stops at an empty drive.
- `ProjectionWithNothingCheckedIsTheDriveAsItIs`: With nothing ticked, after equals now.
- `ProjectionOnAnUnknownDriveHasNoShares`: A drive of unknown size has no used bytes and all shares are zero, with no division by zero.
- `DriftIsNotableFromOnePercentOfTheDrive`: A change in free space since the scan is worth mentioning from exactly one percent of the drive, in either direction.
- `DriftOnASmallDriveNeedsHalfAGigabyte`: On a small drive the limit is 500 MB, since one percent would be too little to mean anything.
- `DriftIsUnknownWithoutTheNumbers`: An old scan file without free space, or a drive that is not there, gives no drift.

## DriveReportBuilderTests

What a drive report says (`DriveReportBuilder` in Core): the title, the opening sentences and every section's facts, taken from a scan.

- `ADriveRootIsALetterAndAColon`: "C:\" and "d:" are drives; a folder, a network share and an empty path are not.
- `ADriveIsCalledByItsLabelAndLetter`: A drive is "Local Disk (C:)" with its label, and "Drive C:" without one.
- `AFolderIsCalledByItsOwnNameAndSaysWhatItHolds`: A folder scan is a folder report named after the folder, its headline says what it holds, and the drive's size is left out.
- `TheHeadlineSaysHowFullTheDriveIs`: A drive with 1600 of 4096 MB in use is "39% full".
- `TheLeadGivesTheTotalsWhereMostOfItIsAndWhatCouldGo`: The sentences under the headline give used and free, name the folder holding more than half, and say how much is usually safe to clear.
- `TheFiguresCountFilesFoldersTheLargestFileAndExtensions`: The four figures are the files, the folders, the largest file's size and the number of extensions.
- `FreeSpaceIsNotPartOfWhatTheScanHolds`: The free-space box is not counted in the bytes, the items or the map.
- `ItemsAreLargestFirstWithTheirShare`: The items under the root come largest first, each with its bytes, share and file count.
- `ItemsBeyondTheEighthAreFoldedIntoOneLine`: Ten items give eight lines and "2 smaller items" with their sum.
- `TheLargestFilesComeWithTheirFolderBelowTheRoot`: The largest files are listed with the folder they are in, equal sizes by name, and a file in the root has no folder.
- `TheLargestFilesAreCappedAndSkipEmptyFiles`: Twenty files give the fifteen largest, and an empty file is never one of them.
- `TheMapOpensTheFolderInsideAWrapper`: A folder that only wraps another shows the inner folder's contents as its boxes.
- `TheMapFoldsTheSmallItemsIntoOneBox`: Items under 1.2% of the scan become one "5 more" box.
- `OnlyWhatIsSafeToClearIsCounted`: Windows.old counts toward the clearable total and comes first; the page file is listed as managed by Windows and is not counted.
- `WithoutAComparedScanThereAreNoChanges`: A scan that is not compared has no changes section.
- `ChangesComeFromTheComparedScan`: A file that grew by 100 MB is the one change listed, and the fourth figure becomes the change since the older scan.
- `NotesComeWithTheItemsSizeAndAShortPath`: A note carries its tag, the path below the root and the item's size; a note on something the scan lacks keeps its full path and has no size.
- `NotesBeyondTheCapAreCountedNotListed`: Twenty-three notes give twenty lines and three left out.
- `DatesAreInTheReadersTimeZone`: The scan time is written in the given time zone, and "MFT" reads as "file table".
- `TypesExtensionsAndAgesAddUpToTheScan`: The types and the seven age classes each add up to the whole scan, and the extensions come largest first.

## DriveReportLayoutTests

The drive report's pages (`DriveReportLayout` in Core), checked on the rectangles and text lines it produces, with every character counted as half the font size wide.

- `TheCoverIsAnExtraFirstPageOnTheBrandsDarkGround`: The cover adds one page in front, filled with Graphite, that says "DRIVE REPORT" and has no page number.
- `EveryPageHasThePapersSize`: Every page is 595.28 x 841.89 points on A4 and 612 x 792 on Letter.
- `ContentPagesAreNumberedOutOfTheirCount`: Each content page says "Page n of N".
- `NothingOnAContentPageIsOutsideTheMargins`: With sixty files and thirty notes, no text and no box crosses a margin on any page.
- `ASectionThatIsLeftOutHasNoHeading`: With every section the seven headings are there; with none the report is one page with the answer alone.
- `ASectionWithNothingToSayIsSkipped`: Without a compared scan and without notes, those two headings are not drawn.
- `ATableThatRunsOverContinuesUnderItsHeadOnTheNextPage`: Sixty files are all listed, and the table's head is repeated on each page it reaches.
- `ANameTooLongForItsColumnKeepsBothEnds`: A 400-character file name is shortened with one ellipsis and keeps its start and its end.
- `ALongNoteWrapsAndKeepsEveryWord`: A note of sixty words wraps onto several lines with every word in order.
- `TheMapNamesAnOpenedFolderAndWhatIsInside`: The map writes the opened folder's name in its title strip and names a box inside it.
- `AFolderReportSaysSoAndHasNoDriveGauge`: A folder report is titled "Folder report" and has no used and free line.

## DriveReportTextTests

The drive report's numbers and dates (`DriveReportText` in Core), which are English whatever language the app is in.

- `SizeKeepsFewerDecimalsAsTheNumberGrows`: Two decimals below 10, one below 100, none above, and whole bytes below 1 KB.
- `SizeHasADecimalPointOnAPcThatWritesACommaElsewhere`: Under a French culture a size still has a decimal point and a count still has commas.
- `SignedWritesAPlusOrATrueMinus`: A change is "+2 KB" or "−2 KB", and no change is "0 B".
- `PercentIsAWholeNumberAndASliverIsNotZero`: A share rounds to a whole percentage, under half a percent reads "<1%", and nothing is above 100%.
- `CountedUsesTheSingularForOne`: "1 file", "1,200 files" and "0 files".
- `DatesAreWrittenOutInEnglishOnThe24HourClock`: "8 December 2026", "8 Dec 2026" and "8 December 2026, 17:05".

## DuplicateFinderTests

Finding files with identical contents, against real temporary files (`DuplicateFinder` in Core).

- `IdenticalFilesFormASetAndDifferentOnesOfTheSameSizeDoNot`: Two identical files form one set with its size, wasted bytes and SHA-256; a third file of the same size and other contents is left out.
- `FilesThatOnlyDifferAfterTheFirstBytesAreToldApart`: Two files that start alike and differ near the end are both looked at and are not a set.
- `FilesThatOnlyDifferBetweenTheSamplesAreToldApart`: Two files that agree in all three samples and differ in between are read in full and are not a set.
- `BigFilesAreReadSideBySideAndOnlyTrueCopiesFormASet`: Of three large files with matching samples, the two true copies form the set, and the odd one is dropped before it has been read to the end.
- `AFileThatChangedSizeSinceTheScanIsLeftOut`: A file that has grown since the scan is not reported as a copy of the one it used to match.
- `FilesUnderTheMinimumSizeAreSkipped`: With a minimum of 1000 bytes, files of 999 are not looked at and files of 1000 are.
- `ASecondNameForTheSameFileIsNotACopy`: A hard link is one file under two names, so it is never offered as a duplicate.
- `ProgressReportsEveryStageInOrder`: Progress goes through the three stages (sizes, samples, whole files) and never back.
- `ACancelledSearchThrows`: A search that is cancelled stops with the cancellation error instead of returning half a result.

## DuplicateGroupTests

What a set of duplicates says about itself, for the list and its filters (`DuplicateGroup` in Core).

- `NameIsTheFirstCopysFileName`: The set is named after its first copy.
- `WastedIsEveryCopyButOne`: Three copies of 500 bytes waste 1000.
- `AllInProgramPlacesNeedsEveryCopyThere`: The "inside program folders" mark needs every copy to be in one; a single copy in Downloads removes it.
- `MentionsLooksInEveryCopysPathWithoutCase`: The search box matches any part of any copy's path, ignoring case, and empty text matches everything.

## EmptyFoldersTests

Finding the folders a scan can delete as empty (`EmptyFolders` in Core).

- `TopmostEmptyFoldersAreListedWithTheirNestedCount`: Only the topmost empty folder of a chain is listed, with how many empty folders are inside it.
- `AFolderWithOneFileAnywhereBelowIsNotEmpty`: One file at any depth keeps the whole chain above it off the list.
- `TheRootItselfIsNeverListed`: An empty scan root is not offered for deletion.
- `FoldersUnderProgramPlacesAreToldApart`: A folder under Program Files is marked as a program place and one under a user's Projects is not.
- `FilesInsideProgramPlacesCountToo`: The same mark works for a file, such as a game file in a Steam library against a copy in Downloads.
- `OnTheSystemDriveOnlyTheUsersOwnFoldersStartTicked`: On the system drive only folders inside the user's Documents and similar start ticked; AppData, the profile's top level, program folders and anything else do not.
- `OnAnotherDriveEverythingOutsideProgramPlacesStartsTicked`: On a data drive a loose empty folder starts ticked and one under Program Files does not.
- `GroupPutsFoldersUnderTheFolderTheySitIn`: The list groups empty folders by their parent.
- `GroupKeepsTheOrderTheFoldersCameIn`: Groups and their folders keep the order of the input.
- `GroupFiltersOnTheFullPathWithoutCase`: The search box matches the full path, ignoring case, and a group with nothing left is dropped.
- `GroupLeavesOutAFolderWithNoParent`: A folder with no parent, which only the root can be, is left out of the groups.

## ExtraInsightsTests

The extra Insights rows (`ExtraInsights` in Core): games, media, developer folders, Downloads, hard links, small and empty, deep and long.

- `GameStoresAreFoundAndCounted`: A Steam library is recognized, with its number of games and their total size.
- `MediaCountsTypesAndScreenshots`: Images, audio and video are totaled, and the files in a Screenshots folder are counted on their own.
- `DeveloperFoldersAreClaimedWhole`: `node_modules`, `.git` and build output beside a project file are each counted whole.
- `DownloadsSeesInstallersAndExtractedArchives`: In the Downloads folder, installers are counted, an archive lying beside its extracted folder is noticed, and the oldest file's date is kept.
- `WithoutADownloadsFolderThereAreNoDownloadsFacts`: When the Downloads folder is not in the scan, or none was given, the row has nothing to show.
- `HardLinkSavingsAreSummedAndCreditedToTheirTopFolder`: The bytes hard links save are added up and credited to the top folder they are in.
- `ADriveWithoutHardLinksHasNoHardLinkFacts`: Without hard links the row has nothing to show.
- `SmallAndEmptyCountsTinyFilesSlackAndNearEmptyFolders`: Files under 4 KB, empty files, wasted cluster space, empty folders and folders holding a single file are each counted, on a tree small enough to add up by hand.
- `DeepAndLongFindsTheDeepestFolderAndThePathsOverTheLimit`: The deepest folder is found, and the paths over 260 characters are counted and listed longest first.
- `APathIsLongFromTwoHundredSixtyOneCharacters`: A path of exactly 260 characters is not long and one of 261 is.

## FacetIconsTests

The app's own icon set as data (`FacetIcons` in Core, written by `tools/make-facet-icons.py`): what the set holds and that every path is one the icon control can read.

- `TheSetHasEveryIconTheAppAsksFor`: The set has 66 icons, and a sample of the names the app uses (Folder, ScanFolder, File, Drive, DriveNvme, Treemap, Tree, Statistics, Settings, Close) are all there.
- `AnUnknownNameHasNoIcon`: A name the set does not have gives no icon, and names are matched exactly: "folder" is not "Folder".
- `EveryPathIsPlainPathData`: Every path of every icon starts with a move and holds only path commands, digits, dots, minus signs and spaces, the form the tool writes and the control parses.
- `EveryIconHasItsMainTone`: Every icon has at least one path in the main tone, so none can vanish where the quiet and accent tones are not drawn apart.
- `OnlyLucideTurnsTheOwnSetOff`: Of the values the IconSet setting can hold, only "Lucide" (in any letter case) picks the Lucide icons; "SpaceSharp", nothing, an empty value and anything unknown all pick the own set.

## FailuresTests

The named sets of errors the app treats as "the file system said no" or "the program could not be started" (`Failures` in Core).

- `FileSystemFailureCoversIoAndAccess`: Missing files and folders, paths that are too long, a file that ends early and access denied all count as file system failures.
- `FileSystemFailureLeavesBugsAlone`: Errors that mean a bug, such as an invalid operation or a bad argument, do not count, so they are not swallowed.
- `LaunchFailureCoversTheShellAndIo`: A Windows shell error and an I/O error count as a failed launch; access denied and an invalid operation do not.

## FileFilterTests

Matching files and folders against a filter (`FileFilter` in Core).

- `PatternsMatchTheWholeNameCaseInsensitively`: `*.mp4` matches `Holiday.MP4` and not a name that merely contains it.
- `SeveralPatternsAreOrEd`: With two patterns a file needs to match either one.
- `WordsAreAndEdSubstrings`: With two words a name must contain both.
- `TypesUseTheExtensionMap`: "videos" matches a file by its extension, and never a folder called Videos.
- `SizeBoundsAreInclusive`: "over 10 MB under 20 MB" includes files of exactly 10 MB and exactly 20 MB.
- `SizeFollowsTheMeasure`: A size condition uses the file size or the size on disk, whichever the map is showing.
- `AgeCutoffsUseLastWrite`: "older than" and "newer than" go by when the file was last written. The filter uses the clock, so the test's dates are measured from now.
- `KindRestrictsFilesOrFolders`: `is:folder` matches only folders and `is:file` only files.
- `PseudoNodesNeverMatch`: The free-space block and a "12 files" group are not real items and never match.
- `EvaluateLightsTheFoldersLeadingToEachMatch`: The result holds the matching file and every folder leading to it, and no other folder.
- `EvaluateCountsOnlyFilesInTheTotals`: When folders match, the file count and byte total stay zero, since those count files.
- `EmptyFilterMatchesEverythingReal`: An empty filter matches every real file and folder.

## FileTypesTests

The table of file extensions and their categories, embedded in Core as `Resources/FileTypes.txt`, and the parser that reads it (`FileCategories`).

- `TheEmbeddedTableLoadsAndIsLarge`: The table is in the build and holds more than 900 extensions.
- `EveryCategoryButOtherHasExtensions`: Every category has extensions listed, except Other, which is what an unknown extension is.
- `CategorizeLooksUpTheExtensionWithoutCase`: `.jpg` and `.JPG` are images; an unknown extension and no extension are Other.
- `AmbiguousExtensionsGoToTheBigFiles`: Extensions with two meanings go to the one whose files are large, such as `.ts` to video.
- `EveryEntryInTheTableIsLowercaseDottedAndListedOnce`: Every entry in the file starts with a dot, is lowercase and appears under one category only.
- `TheParserReadsHeadingsCommentsAndSpacing`: Headings, comments, extra spaces and mixed case are read, and an extension listed twice gets its last category.
- `TheParserRejectsABrokenTable`: An unknown category, entries under Other, an entry before any heading and an entry without a dot are errors.

## FilterSpecTests

Reading a filter from what the user types, writing it back as text, and keeping typed conditions apart from ones set on the controls (`FilterSpec` in Core).

- `EmptyTextIsEmpty`: Empty text and spaces give an empty filter.
- `ParsesTheClassicCleanupQuery`: "videos over 500MB not touched in 2 years" becomes a type, a minimum size and an age, with no words left over.
- `BareExtensionBecomesAPattern`: `.iso` is read as the pattern `*.iso`.
- `PatternsAreKeptAsWritten`: Patterns with `*` are kept in order.
- `PlainTextIsANameWord`: A plain word is looked for in names.
- `FillerWordsAreIgnored`: Words like "show", "all", "the" and "that are in" are dropped.
- `ParsesMinimumSizes`: "over", "larger than", "at least", `>` and `>=` set the minimum; a bare number is megabytes, and a decimal comma works like a point.
- `ParsesMaximumSizes`: "under", "smaller than", "at most" and `<` set the maximum.
- `ParsesAges`: "older than", "not modified in", "unused for" and similar set the age in days, with "a" and "one" read as 1.
- `ParsesRecency`: "newer than", "in the last" and "within the last" set the recency in days.
- `ParsesKinds`: "files" and `is:file` restrict to files, "folders" and `is:folder` to folders.
- `ParsesTypeLists`: `type:video,audio` picks both types.
- `TypeWordsAreCaseInsensitive`: "Zips" and "EXECUTABLES" are understood.
- `ToTextRoundTrips`: A filter written back as text and read again is the same filter.
- `ToTextUsesTheCanonicalForm`: The text written back uses one fixed wording and order.
- `DescribeReadsAsASentence`: The description shown in the UI reads "video, over 500 MB, untouched for 2 years".
- `PeriodPicksTheLargestWholeUnit`: A number of days is written with the largest unit that divides it: 14 days is "2 weeks", 365 is "1 year".
- `RetypingTakesBackWhatTheEarlierTextSet`: Typing "videos over 1GB" and then changing it to "over 500mb" unpicks Video. This is the bug fixed in 2.10.1.
- `RetypingTakesBackEveryKindOfConditionNotOnlyTypeAndSize`: The same holds for a maximum size, both age limits and files-or-folders.
- `RetypingLeavesWhatTheControlsSet`: Conditions set on the tiles and scales, or moved there after typing, are not taken back.
- `RetypingWithNoEarlierTextOnlyAdds`: Text typed into an empty box adds to what the controls already hold.

## FileSpreadTests

The filter drawer's two charts (`FileSpreads` in Core): a scan's bytes by file size and by file age, and where the two handles under each chart stand for a filter's bounds.

- `Bytes_are_added_up_by_the_size_of_each_file`: Each file's bytes land in the class its size falls in, through the folders, and the classes add up to the whole.
- `Bytes_are_added_up_by_how_long_ago_each_file_changed`: Files changed today, months ago and years ago land in their age classes, the oldest in the last one, and a date in the future counts as now.
- `A_file_with_no_date_counts_for_size_but_not_for_age`: A file whose date is unknown is in the size chart and left out of the age chart.
- `A_stopped_walk_gives_no_spread`: A walk that is cancelled returns nothing, so a replaced scan's numbers are never shown.
- `No_bounds_put_the_handles_at_the_two_ends`: With no bound the low handle is at the left end and the high one at the right end, for sizes and ages alike.
- `A_bound_on_an_edge_puts_its_handle_on_that_edge`: A bound that is one of the chart's edges puts its handle exactly there.
- `A_bound_between_two_edges_keeps_the_whole_class_it_falls_in`: A typed bound such as 500 MB, which is no edge, puts its handle so the class it falls in stays inside the range.
- `The_high_handle_stays_right_of_the_low_one_whatever_the_bounds`: Bounds that cross, or lie past the last edge, still leave one class between the handles.
- `Handle_places_give_back_the_edges_and_the_ends_give_no_bound`: A handle on an edge gives that edge as the bound, and a handle at an end gives none.
- `Places_and_bounds_agree_for_every_pair_of_edges`: Every pair of handle places turns into bounds and back into the same places.

## FolderTreeTests

The Tree view's lines: what a folder lists, each line's share of it, and the order (`FolderTree` in Core).

- `AFolderListsItsFoldersAndFilesLargestFirst`: A folder's lines are its folders and files, largest first, each with its bytes and share.
- `FoldersOnlyLeavesTheFilesOut`: With files turned off only folders are listed.
- `FoldersAreCountedAtAnyDepthAndFilesHaveNone`: A folder's count includes folders at every depth below it, and a file's is zero.
- `TheShareIsOfTheFolderTheLineIsIn`: A line's share is of its own parent, not of the whole scan.
- `FreeSpaceIsNeitherListedNorCountedInTheShares`: The free-space block is not a line and is not in the total the shares are taken from.
- `AnEmptyFolderHasNoLinesAndAShareOfZero`: An empty folder lists nothing, and its own line has a share of zero.
- `InAFolderOfNoBytesEveryShareIsZero`: In a folder that holds no bytes every share is zero and not the result of dividing by zero.
- `NameSortsIgnoringCaseAndFlips`: Sorting by name ignores case and reverses when asked.
- `ModifiedPutsTheNewestFirstAndTiesGoByName`: Sorting by date puts the newest first, and equal dates fall back to the name.
- `TheFilesColumnSortsByFileCountAndTiesGoByName`: Sorting by files uses the file count, on a tree where that order differs from the order by size.
- `TheFoldersColumnSortsByFolderCountAndTiesGoByName`: Sorting by folders uses the folder count, on the same tree.
- `SizeOnDiskIsUsedWhenAsked`: With size on disk chosen, the bytes and the order follow it.
- `RememberedFolderCountsAreUsedAndFilledIn`: Folder counts are taken from the cache when they are there and added to it when they are not.

## FsNodeTests

The tree's node (`FsNode` in Core): paths, totals summed up the tree, removing and replacing parts, free space, and finding things.

- `FullPathIsBuiltFromTheNamesUpTheTree`: A node's path joins the names from the root down, without doubling the backslash after a drive, and a group node has its folder's path.
- `ARescannedFolderTakesTheOldOnesPlaceNameAndPath`: After "Rescan this folder" the new subtree sits where the old one was, under the old name, and the old one is detached.
- `ARescannedFolderUpdatesEveryAncestorsTotalsAndOrder`: Every folder above the rescanned one gets its size, size on disk, file count and newest date updated and its children sorted again.
- `ReplacingANodeThatIsNotAChildThrows`: Replacing something that is not in the folder is an error, not a silent no-op.
- `FinishDirectorySumsSizesCountsAndNewestDate`: Finishing a folder sums its children's sizes and counts and takes the newest date.
- `FinishDirectorySortsChildrenLargestFirst`: Finishing a folder also sorts its children largest first.
- `RemoveFromTreeSubtractsFromEveryAncestorAndResorts`: Deleting a file takes its bytes and count off every folder above it and sorts them again.
- `RemovingTheRootThrows`: The scan root cannot be removed.
- `FreeSpaceIsAddedToTheRootTotals`: The free-space block becomes a child of the root and is part of the root's size.
- `HidingFreeSpaceKeepsTotalsConsistent`: Hiding free space takes it out of the root's size and showing it puts it back, while the free bytes stay known.
- `DeletedBytesBecomeFreeSpace`: Bytes freed by a delete are added to the free-space block.
- `RegisterFreedSpaceDoesNothingWithoutAFreeSpaceNode`: On a folder scan, which has no free-space block, freed bytes change nothing.
- `FindDescendantIsCaseInsensitiveAndReturnsNullWhenMissing`: A folder is found by its path in any case; a missing path or a file's path gives null.
- `DescendantFilesSkipsPseudoNodes`: Walking the files leaves out the free-space block.
- `DescendantDirectoriesIncludesSelf`: Walking the folders starts with the folder itself.
- `IsAncestorOfWalksUpTheTree`: A folder is an ancestor of everything below it, and of nothing above it or itself.
- `ExtensionIsLowercaseAndEmptyForFolders`: A file's extension is lowercase, and a file without one and a folder with a dot in its name have none.
- `SortByResortsTheWholeSubtree`: Switching between file size and size on disk sorts every level again.

## GroupingTests

Which of a folder's children are drawn on the map and which are merged into one "N files" block (`Grouping` in Core).

- `CutoffIsTheFirstChildUnderTheBudget`: Children are shown down to the first one too small to draw.
- `CutoffIsTheCountWhenEveryChildIsBigEnough`: When all are big enough, all are shown.
- `CutoffIsZeroWhenNoChildIsBigEnough`: When none is, all are merged.
- `CutoffUsesTheRequestedMeasure`: The cut follows file size or size on disk, whichever is shown.
- `BadBudgetsGroupEverything`: A scale of zero, infinity or "not a number" merges everything instead of failing.
- `OnScreenMergesEverythingInATinyFolder`: A thousand files in a 40 by 40 pixel box are one block.
- `OnScreenOpensAnEqualSizedFolderThatFillsTheWindow`: Many equal files are all shown when each has room, and all merged when the box is small.
- `OnScreenShowsTheLargestOnesWhenThereIsRoom`: The four large files are shown and the two tiny ones merged.
- `OnScreenCutsOnlyWhenTheAreaDoubles`: The cut moves only when the box's area passes a power of two, so the map does not flicker while a window is resized.
- `OnScreenWithNoRoomOrNoSizeGroupsEverything`: A box with no width, or a folder with no bytes, merges everything.
- `ThinTailFindsLeftoversBesideOneLargeChild`: Small children squeezed into a thin column beside one large child are found, so the map can fold them into one block.
- `ThinTailLeavesAColumnOfSquarishBoxesAlone`: A column of many small boxes that are not slivers is left as it is.
- `ThinTailNeedsTwoBoxesToFold`: A strip with one box in it, or a folder with nothing laid out, has nothing to fold.
- `ThinTailLeavesALargeShareAlone`: A column that holds a third of the folder is a real part of it and is not folded.
- `ThinTailSkipsAChildWithoutABox`: A child that got no box does not hide the strip the others are in.
- `ThinTailIsTheSameAtAnyZoom`: The answer depends on shapes only, so zooming never changes which children are folded.

## HoverFactsTests

What the map's hover card says about a folder's contents and a file's place in its folder (`HoverFacts` in Core).

- `TheTopCategoryIsTheOneWithTheMostBytes`: A folder with two small pictures and one large film in a subfolder has video as its top category: bytes decide, not the number of files, and subfolders count.
- `AFolderWithoutBytesHasNoTopCategory`: A folder holding only an empty file, and a folder holding nothing, have no top category.
- `TheLargestFileKnowsHowManyFilesItLeads`: The largest of three files in a folder is told it leads three; a smaller file and a folder get no such fact, and a larger file in a subfolder does not count against it.
- `ATieOrAFileOnItsOwnIsNotTheLargest`: Two files of the same size are neither the largest, and a folder's only file is not called the largest of one.
- `TheMeasureDecidesWhichFileIsLargest`: A file that is large by size but small on disk is the largest by file size, and the other file is the largest by size on disk.

## InspectSummaryTests

The figures of the Inspect window for one item or a selection (`InspectSummary` in Core).

- `TheHeadlineCountsSizesAndSharesComeFromTheItemAndItsParent`: Size, files, folders, newest and oldest dates and the share of the parent are right for a folder directly under the root.
- `FoldersCountsTheFoldersBelowAndNotTheItemItself`: A folder with no subfolders counts none, and the inspected folder is not counted among its own.
- `LargestSkipsThinWrappersAndNestedDuplicates`: A chain of folders that only wrap one another is shown as one line, and an item is not listed again inside its parent.
- `LargestLeavesARemainder`: When the list is cut short, the rest is given as bytes and files.
- `RelativeNamesAreBuiltFromTheInspectedFolder`: Names in the list are paths from the inspected folder down.
- `TypeBreakdownIsLargestFirstWithOtherLast`: Types come largest first, with Other last even when it is the largest.
- `AgeBucketsSumToTheWhole`: The four age bands hold the right bytes and add up to the total.
- `EachAgeBandStartsAtItsDayLimit`: 29 days is this month and 30 is this year; 364 and 365, 1094 and 1095 are the other limits.
- `CalloutNamesTheDominantItem`: When one item is most of the folder, the callout names it with its percentage.
- `ChangeAndNewnessAreComputedButNotCalledOut`: With a comparison, the change in bytes and "new since last scan" are worked out, and neither adds a callout.
- `RankIsAmongSiblingsOfTheSameKind`: An item's rank is among the folders, or among the files, of its parent, and a selection of several has none.
- `TheMedianIsTheMiddleFileOrTheMeanOfTheTwoMiddleOnes`: The median file size is the middle one of an odd count, the mean of the middle two of an even count, and zero for none.
- `OldFoldersReportTheirAge`: A folder whose files are all years old reports them in the oldest band.
- `SelectionListsTheItemsThemselves`: For several selected items the list is those items, with their share of the scan and no callouts.
- `SingleFileHasNoListsAndNoFolderCallouts`: A single file has no list of contents and no callouts.
- `InAScanOfNoBytesThereIsNoShareOfTheScan`: In a scan that holds no bytes the share of the scan is left out, with no division by zero.
- `SizeOnDiskMeasureIsHonored`: With size on disk chosen, sizes, order and shares follow it.
- `PercentShowsOneDecimalOnlyBelowTen`: 46% is whole, 8.9% has a decimal, and a tiny share reads "<0.1%".
- `EveryAgeBandHasAName`: Each of the four age bands has its text in the strings file.

## KeyboardLayoutsTests

The keyboards the shortcut sheet can draw, and which one a Windows layout id picks (`KeyboardLayouts` in Core).

- `WindowsLayoutIdsMapToTheRightKeyboard`: Twenty-five Windows layout ids map to the right keyboard, and an unknown id or none gives QWERTY.
- `TheLayoutsAreTheEightTheSheetOffersWithQwertyFirst`: The list holds the eight layouts with QWERTY first. The tests below walk this list, so this one makes sure it is not empty.
- `EveryLayoutPrintsEachShortcutKeyOnce`: Every key a shortcut uses is on every layout exactly once, so it can be lit.
- `EveryLayoutHasTheRowLengthsTheDrawingExpects`: Every layout has rows of 13, 12, 11 and 10 keys and no blank key.
- `NoLayoutPrintsTheSameKeyTwice`: No layout shows a key twice.
- `IsoLayoutsHaveTheTwoExtraKeysAndAnsiLayoutsDoNot`: The five European layouts have the two extra keys of an ISO keyboard, and the three others have exactly the keys of the four rows.
- `LayoutNamesAreUnique`: No two layouts share a name, ignoring case.
- `UnknownNameFallsBackToQwerty`: A layout name the app does not know gives QWERTY.
- `FindIgnoresCase`: A layout is found by its name in any case.

## LabelWrapTests

Breaking a file name over several lines in a map box (`LabelWrap` in Core). The tests count width in characters so the expected lines can be read off.

- `ANameThatFitsStaysOnOneLine`: A name shorter than the line is returned as one line.
- `TheExtensionGoesToItsOwnLine`: `UplayService.exe` at 12 characters breaks before the dot: `UplayService` and `.exe`.
- `WordsThatStartWithACapitalBreakThere`: At 8 characters the same name breaks at the capital as well: `Uplay`, `Service`, `.exe`.
- `SpacesBreakAndAreDropped`: A name with spaces breaks at a space, and that space is not carried to either line.
- `WithoutANaturalBreakTheLineIsFilled`: A name with no capitals, spaces or dots is cut where the line is full.
- `NoStubIsLeftForTheLastLine`: Eight letters at seven to a line are not split seven and one: every line has at least the minimum length, and the lines together are the whole name.
- `WhatDoesNotFitIsNotBroken`: A name that needs more lines than allowed, an empty name and a limit of no lines all give no split at all.
- `TheGuessOnlySpeedsUpTheSearch`: Whatever starting guess is passed for where the line ends, too low, right or too high, the lines come out the same.

## LayoutRectTests

The rectangle the map is laid out in (`LayoutRect` in Core).

- `TheEdgesAndAreaComeFromThePositionAndSize`: Left, top, right, bottom and area follow from the position and size.
- `APointIsInsideFromTheLeftAndTopEdgeUpToButNotOnTheRightAndBottom`: The left and top edges are inside and the right and bottom edges are not, so a point on a shared edge belongs to one box only.
- `ARectangleWithNoWidthOrNoHeightIsEmpty`: Zero or negative width or height is empty; any positive size is not.
- `TwoRectanglesIntersectInTheAreaTheyShare`: The intersection of two overlapping rectangles is the area they share.
- `RectanglesThatOnlyTouchOrAreApartDoNotIntersect`: Rectangles side by side, one above the other or apart share nothing.

## LiveTreeTests

The map that is drawn while a scan is still running (`LiveTree` in Core).

- `NothingRecordedGivesNoSnapshot`: Before anything has been read there is nothing to draw.
- `StandInsHoldTheFilesReadSoFarAndFinishedFoldersGoInWhole`: A folder still being walked is drawn as a stand-in holding the files read so far; once finished, the real folder takes its place.
- `TheRootIsNeverSharedEvenWhenFinished`: The live map's root is always its own node, so the finished tree is never changed by the drawing.
- `DeepFoldersWaitForTheirAncestorAtTheDepthLimit`: Folders deeper than the limit are not drawn by themselves; they appear when their ancestor at the limit is finished.
- `FilesBelowTheDepthLimitCountIntoTheStandInAtTheLimit`: Files read below the limit still add to the size shown, as a "still reading" block in the folder at the limit.
- `AnEarlierScanGivesFoldersStillBeingWalkedTheirSize`: With an earlier scan as a guide, a folder not yet read is drawn at its earlier size until the real figure passes it.
- `TheExpectedTotalShowsWhatIsNotReadYetAsOneBox`: With the drive's used bytes known, what has not been read yet is one block.
- `AChildRecordedBeforeItsParentIsHeldUntilTheParentArrives`: Files reported for a folder whose parent is not known yet are kept and shown when the parent arrives.
- `ChangedFlagsOnlyNewRecords`: The "something changed" flag is set by new records and cleared by taking a snapshot, so the map is not redrawn for nothing.
- `TheWalkerFeedsTheLedgerAndTheLastSnapshotIsTheFinishedTree`: A real folder walk with the live map on ends with a snapshot that matches the finished tree and shares its nodes.

## LocalizationTests

Every string key the code asks for exists, and text and numbers follow the chosen language (`Strings` and `AppLanguages` in Core).

- `EveryKeyWrittenOutInTheCodeExists`: Every `Strings.Get("...")` and `Strings.Format("...")` in the app and in Core names a key that is in `Strings.resx`.
- `EveryKeyPutTogetherAtRunTimeIsInTheTable`: Every key the code builds from a prefix, such as `"Density_" + density`, has a row in the test's table, and the table has no row the code no longer uses. A new prefix fails this test until it is added.
- `EveryKeyPutTogetherAtRunTimeExists`: Every key those prefixes can become exists: one per achievement, export column, age band, settings tab and so on. The settings tabs and label sizes are read from the source file so the test cannot drift from it.
- `NorwegianIsAvailableAndTranslates`: Norwegian is offered, and under it the text and the category names are Norwegian.
- `ResolveFallsBackToWindowsForUnknownCodes`: A missing or unknown language setting gives the Windows language.
- `FormatUsesTheCurrentCultureForNumbers`: A number put into a string is grouped the Norwegian way under Norwegian.
- `FrenchCultureFormatsWithADecimalComma`: Under French, sizes and percentages use a decimal comma and the text is French.
- `SuiteRunsUnderTheInvariantCulture`: The tests run with English text and decimal points whatever the PC is set to. Fails if `TestCulture` stops working.
- `FormattingFollowsTheCurrentCulture`: Under eight cultures, sizes, percentages and grouped numbers match that culture's own formatting, and text comes from its translation or English, never a bare key.

## MftScannerTests

Reading a drive's file table, against small NTFS volumes built in memory by `MftImage` (`MftScanner` in the app).

- `ReadsAPlainTree`: Folders and files are read with their sizes, sizes on disk and dates, and the hidden system files are left out.
- `HiddenMetafilesAppearOnlyWhenAsked`: `$MFT` is listed only when hidden items are included.
- `ShortReadsDoNotShiftRecords`: When the drive returns less than was asked for, at odd sizes, records are still read at the right places.
- `RecordStraddlingAnExtentBoundaryIsParsed`: A record split across two fragments of the table is put together.
- `FragmentedTableInOneAttributeIsFollowed`: A table in several fragments is read in order.
- `AttributeListPiecesAreResolved`: A table so fragmented that its own map is spread over several records is still read to the end.
- `ExtentsShorterThanTheValidLengthAreRejected`: A table whose fragments do not cover its stated length stops the scan with a clear error.
- `UnterminatedRunListInRecordZeroIsRejected`: A damaged fragment list in the table's own record stops the scan.
- `InvalidFirstRecordIsRejected`: A table whose first record is blank stops the scan.
- `RecordClaimingAnotherNumberStopsTheScan`: A record that says it is a different record means the reads are off, and the scan stops and says so.
- `TornRecordIsSkippedAndCounted`: A record that failed its own consistency check is skipped and counted, and the rest is read.
- `MalformedAttributeChainDropsOnlyThatRecord`: A record with a broken attribute is skipped and counted, and its neighbors are read.
- `OutOfRangeTimestampBecomesUnknown`: An impossible date becomes "unknown" instead of an error.
- `StaleParentReferenceIsNotLinked`: A file pointing at a folder record that has since been reused is left out, and only that file.
- `AHardLinksSizeIsCountedOnceUnderItsFirstName`: A file with two names has its size under the first, and the second is marked as a link that remembers the size.
- `WhenTheFirstNamesFolderIsExcludedTheSizeMovesToTheNameThatIsLeft`: If the folder of the first name is excluded, the size is counted under the other name.
- `WhenTheFirstNameItselfIsExcludedTheSizeMovesToTheNameThatIsLeft`: The same when the first name itself matches an exclusion.
- `ExcludingTheSecondNameLeavesTheFirstAsItWas`: Excluding the second name changes nothing for the first.
- `SameNameInTwoNamespacesIsOneLink`: A long name and its short 8.3 name are one file, not two.
- `ExtensionRecordsNeedTheRightSequenceAndAListing`: A file spread over several records is put together only from records it lists, with the right sequence number.
- `SparseAndCompressedUseTheOnDiskSize`: Sparse and compressed files report what they really take on disk.
- `ReparsePointFoldersAreNotDescended`: A junction is not followed, so nothing is counted twice.
- `DeepTreeDoesNotOverflowTheStack`: Twelve thousand folders inside one another are read without a crash.
- `WideFolderIsComplete`: A folder with forty thousand files has all of them.
- `CancellationStopsReadingAndBuilding`: Cancel stops the scan both while reading and while the tree is being built.
- `ProgressEndsWithTheFinalCounts`: The last progress report has the final file, folder and byte counts.

## MiddleEllipsisTests

Shortening a name from the middle so its start and its extension stay readable (`MiddleEllipsis` in Core).

- `ATextThatFitsIsLeftAlone`: A name that fits, and an empty one, are returned unchanged.
- `TheStartAndTheEndAreKept`: A long file name keeps its start and its end around the mark.
- `TheResultIsTheLongestThatFits`: For four widths the result uses all the room: one place for the mark and the rest split between start and end, with the start getting the odd one.
- `WithNoRoomOnlyTheMarkIsLeft`: With room for one character or none, only the mark is left.

## MockSystemTests

The pretend PC behind `--mock` (`MockSystem` in Core), used for screenshots and for trying things without a scan.

- `TheSampleDriveIsTheSameEveryTime`: Two builds give the same files with the same sizes and the same sizes yesterday.
- `TheSampleDriveLooksLikeAWindowsSystemDrive`: The drive has Windows, Users and a 16 GB page file at the top.
- `RootHasFreeSpaceAndTheInfoDescribesIt`: The root has a free-space block, and the scan's header matches the tree and is newer than the baseline's.
- `EveryNodeIsMarkedAgainstYesterday`: Every file is compared with yesterday, with new, grown, shrunk, unchanged and gone ones all present, and a folder's earlier size adds up from its files.
- `ChildrenAreSortedLargestFirst`: The top level is sorted largest first.
- `EveryFileIsDatedWithinTheLastFiveYears`: No file is dated in the future or more than five years back.
- `EveryDriveHasAMapOfItsOwn`: The five drives and the scanned folder all differ in what is at their top level, so two tabs on the pretend PC never show the same map.
- `EachPlaceHoldsWhatItsNamePromises`: D: has Media, E: a games Library, F: System Images, G: Install Media and the Projects folder Datasets; each tree is named by its own root, and none but the system drive has a Windows folder.
- `ADrivesMapComesToWhatTheDriveListSaysIsInUse`: For every drive the tree adds up to the used figure the drive list shows, within 10 MB, and the free space is the rest of the drive.
- `TheFolderScanHasNoFreeSpaceAndComesToItsSavedSize`: The Projects folder's tree has no free-space block and comes to the size its saved scan states.
- `OnlyAnNtfsDriveWasReadFromItsFileTable`: The three NTFS drives say they were read from the file table; the exFAT disk, the FAT32 stick and the folder say they were walked.
- `NoFileOnTheFat32StickReachesFourGigabytes`: The largest file on the FAT32 stick is over 1 GB and under 4 GB, the most FAT32 can hold.
- `EveryPlaceHasEveryKindOfChangeSinceYesterday`: Each of the six places has more than 300 files, all compared with yesterday, with new, grown, shrunk, unchanged and gone ones all present, so the Changes view has something to show in any tab.
- `EveryPlaceIsTheSameEveryTime`: Two builds of each place give the same files with the same sizes.
- `ASavedScanSaysTheFileCountItsMapWillShow`: The file count on each saved scan is the count of the tree that opens from it.
- `TwoDrivesHaveNoSavedScan`: D: and G: have no saved scan, so the scan switcher's "Not scanned yet" list is never empty on the pretend PC.
- `TheDrivesAreTheMockupsFive`: There are five drives starting with C:, each with less used than its size.
- `RecentScansAreNewestFirstWithADriveAndAFolder`: The recent scans are newest first, start with a drive and include a folder.
- `TheMockAchievementsShowAFewUnlocksAndNoneOfTheRareOnes`: Four achievements show as unlocked, and not Collector or Whale.
- `UnlockingInTheMockStoreLeavesTheRealFileAlone`: Unlocking on the pretend PC raises the toast and does not touch the real achievements file.
- `ThePretendPcHasNoSettingsOfItsOwner`: Text size, reading font, motion, contrast, color vision and the supporter key are reset, so screenshots do not show the developer's own settings.

## NamePatternsTests

The exclusion list from Settings: one name or wildcard pattern per line (`NamePatterns` in Core).

- `MatchesWildcardsCaseInsensitively`: Names and `*` patterns match the whole name in any case; blank lines and `#` comments are skipped.
- `EmptyMatchesNothing`: An empty or missing list excludes nothing.

## NoteBookTests

The notes a user writes on folders and files (`NoteBook` in Core): finding them by path, which ones stand in the way of a delete, and how they are saved.

- `ANoteIsFoundWhateverTheCaseOrTheTrailingSeparator`: A note written on `C:\Users\you\Models\` is found for the same path in another letter case and without the last separator, and not for its parent.
- `ASecondNoteOnTheSameItemReplacesTheFirst`: Writing a note on an item that has one leaves a single note, the new one.
- `RemovingANoteSaysWhetherThereWasOne`: Removing a note returns true the first time and false the second.
- `AFolderWithALongerNameIsNotInsideTheShorterOne`: `C:\Users2\you` is not inside `C:\Users`, a folder is not inside itself, and another drive is not inside this one.
- `AScanGetsTheNotesOnItsOwnDriveNewestFirst`: A scan of `C:` gets the notes on `C:` newest first and none from `D:`; a scan of a folder gets the note on that folder.
- `AKeepNoteGuardsItsItemWhatIsInsideItAndWhatHoldsIt`: A Keep note is reported for its own item, a file inside it and a folder above it, and not for a neighbor.
- `OnlyKeepNotesGuard`: Can go and Ask first notes do not stand in the way of a delete.
- `ANoteOfSeveralLinesIsOneLineInTheFileAndReadsBackTheSame`: A note with a line break, a tab and a backslash is written as one line and reads back identical.
- `ALineThatCannotBeReadIsSkipped`: Empty, short, non-numeric, unknown-tag and pathless lines are left out and the good line is kept.
- `NotesAreWrittenToAFileAndReadBack`: A missing file reads as no notes, and saved notes read back the same.
- `ANoteFindsItsItemInAScanAndNothingWhenTheItemIsGone`: A path resolves to its node whatever the letter case, the root resolves to the root, and a missing folder or another drive resolves to nothing.
- `TheSampleNotesAreAllOnThingsTheSampleDrivesHave`: every note the pretend PC comes with sits on a folder one of its five drives really has, each drive has at least two, and all three tags are used.
- `TheStampChangesWhenTheFileIsWrittenAndIsEmptyWithoutAFile`: The notes file's stamp is empty with no file, steady between writes and different after one, which is how a note written in Visual Studio Code is noticed.

## PaletteDraftTests

A palette being edited in the palette editor (`PaletteDraft` in the app).

- `HexParsesTheUsualSpellings`: `#4F7CAC`, `4f7cac`, the short `#ABC` and `0xFF0000` are all read.
- `HexRejectsAnythingElse`: Empty text, five digits, letters past F and a color name are refused.
- `HexRoundTrips`: A color written as hex reads back as the same color.
- `GenerateGivesTwelveDistinctColors`: Each way of spreading colors from a base color gives twelve different ones.
- `RainbowKeepsNeighborsApart`: A rainbow spread has no two colors close enough to confuse.
- `ClosePairsFindsNearDuplicates`: Two nearly identical colors are reported as a close pair, by their positions.
- `DerivedCategoriesFollowTheFolders`: File-type colors are derived from the folder colors until one is set by hand.
- `FromSchemeRecoversATintAndNamesOnlyTheOverrides`: Opening Graphite for editing stores its file colors as one tint, and writes down a file-type color only where it differs from the derived one.
- `ADraftOfABuiltInPaletteTurnsBackIntoTheSameColors`: Every built-in palette, opened for editing and saved again unchanged, has the same colors as before.
- `JsonRoundTripsThroughTheFileReader`: A palette saved as JSON and read back keeps its name, theme, colors, tint and overrides.
- `FileNameDropsWhatWindowsCannotHold`: A palette's file name replaces characters Windows does not allow, and an empty name becomes "Palette". This one passes only on Windows, since it asks the system which characters are not allowed.

## PaletteRecipeTests

Making a palette from a few sliders or from a picture (`PaletteRecipe` in the app).

- `EverySpreadMakesTwelve`: Every spread makes twelve folder colors and a four-color sample.
- `LevelStepLightensEachLevel`: With a level step, the first color is unchanged and the last is clearly lighter.
- `ApplyReplacesFoldersAndDropsOwnFiles`: Applying a recipe replaces the folder colors and returns file colors to being derived.
- `FixMakesEveryLabelReadable`: "Fix" on twelve identical greys makes every label readable and leaves fewer close pairs.
- `ReadableLeavesAGoodColorAlone`: A color that already carries a readable label is not changed.
- `PictureHuesComeFromItsPixels`: A picture that is mostly red with some blue gives a red first and a blue second.

## PaletteTests

The built-in palettes (`Palette` and `ColorScheme` in the app). These look only at the palettes that ship with the app, not at ones saved on the PC the tests run on.

- `EveryBuiltInSchemeHasAColorForEveryCategory`: Every built-in palette has a color for every file category.
- `AShortCategoryListIsPaddedToTheFullSet`: An old palette with eight file-type colors gets the rest filled in.
- `TwelveBuiltInPalettesPerTheme`: There are twelve dark and twelve light palettes with different names, and ten named ones are in the right theme.
- `EveryBuiltInPaletteButRetroHasTwelveDistinctFolderColors`: Every built-in palette except Retro has twelve different folder colors.
- `RetroKeepsItsSevenColorsAndRepeatsThemToFillTheTwelvePlaces`: Retro has seven colors, repeated from the start to fill the twelve places.
- `AboutKeyIsThePaletteNameWithoutSpacesOrPunctuation`: The string key for a palette's description is its name with spaces and punctuation removed.
- `EveryBuiltInPaletteHasALineAboutIt`: Every built-in palette has its line of description in the strings file.

## PathLoopsTests

Spotting a folder that contains copies of itself over and over, and shortening a very long path (`PathLoops` in Core).

- `ANestedCopyIsFoundWithItsPeriodAndCount`: A four-folder unit repeated 170 times is found, with where it starts, its length and the count.
- `TwoCopiesAreNotALoop`: A name or a pair of names appearing twice is ordinary and is not reported.
- `ThreeCopiesAreTheFewestThatMakeALoop`: Three copies in a row are a loop.
- `CopiesAreComparedWithoutCase`: Copies that differ only in case count as the same.
- `ASingleFolderRepeatedCountsToo`: One folder name five times in a row is a loop of length one.
- `CompactKeepsBothEndsUnderTheLimit`: A long path is shortened to the limit by dropping folders from the middle, keeping the start and the last name.
- `CompactLeavesAPathThatFitsAlone`: A path at or under the limit is returned unchanged.
- `CompactCutsTheEndWhenThereAreTooFewFoldersToDropAny`: A long path of only a few very long names is cut at the end, to exactly the limit.

## ReportPdfTests

The drive report as a file (`ReportPdf` and `ReportFonts` in the app), with system fonts standing in for the bundled ones.

- `AReportIsWrittenAsAPdfAndTheStreamIsLeftOpen`: A small report with its cover is written as a PDF that starts with "%PDF-" and ends with "%%EOF", and the stream stays open.
- `TextTwiceAsLargeIsTwiceAsWide`: A line measured at 20 points is twice as wide as at 10, and an empty text has no width.
- `TextInAScriptTheFontLacksStillHasAWidth`: Japanese text set in the wordmark's typeface, which lacks it, still takes up room.

## RetiredSettingsTests

Settings saved by an older version that name something a later version removed (`AppSettings` in Core).

- `TheEverythingDensityGoesBackToWhatWasUsedBefore`: A settings file with the removed "Everything" density takes the density that was in use before it; with none remembered, or one that is not a real density, it takes Maximum. Any other density is left alone, and the remembered one is cleared either way.
- `KeysOfSettingsThatWereRemovedAreSkipped`: A settings file that still holds the filter rail's two keys, removed in 3.1, loads, and the settings it does know are read.

## ScanArchiveTests

The scans older than the last two, kept so the timeline can compare with them (`ScanArchive` in Core), and the progress a scan file reports while it is read.

- `AnOlderScanIsNamedAfterItsSaveAndItsTime`: An older scan of `C` from a given second is `C.20261206T080300Z.sharpmap` in the `older` folder, and the time reads back from the name.
- `AFileOfAnotherSaveOrWithoutATimeIsNotAnOlderScan`: A file of another drive, with no time in its name, or with another extension is not taken for one.
- `ARecentDayKeepsItsLastTwoScans`: Of four scans in the last day, the two newest are kept.
- `AfterAWeekEachWeekKeepsItsNewestScan`: Past the recent days, three scans in one week leave the newest, and a scan in the next week is kept too.
- `NothingIsKeptPastTheLastWeek`: A scan in the last kept week stays; one a day older and one from long ago go.
- `ADriveScannedManyTimesADayNeverKeepsMoreThanItsLimit`: Eight scans a day for 120 days leave at most two per recent day plus one per week.
- `KeepingAScanMovesItInAndThinsTheRest`: The previous scan moves into the older scans, the day's third scan and a very old one are deleted, and the sizes add up.
- `OlderScansGoWithTheirSaveOrPastTheCutoff`: Pruning deletes an older scan past the age limit and one whose drive has no save left, and keeps the rest.
- `DeletingEverythingCountsWhatWent`: Deleting all older scans reports the files and bytes removed, and a second delete finds nothing.
- `ReadingAScanSaysHowFarItIsAndEndsOnTheWholeCount`: Reading a scan of 10,000 files reports at 4,096, 8,192 and 10,000, and the tree and header agree on the count.
- `ACancelledReadStopsAtTheNextReport`: With the read cancelled, it throws at its first report and reports nothing.
- `AScanTooSmallToReportStillReadsWithACancelledToken`: A scan with fewer files than one report reads through.

## ScanCardDockTests

Where the scanning card goes when it is dragged and dropped (`ScanCardDock` in Core).

- `APlaceHasItsSpot`: Each corner and the center has its position, a margin in from the edges, and an unknown place is the bottom right.
- `ThePointersQuarterNamesTheCorner`: The quarter of the map the pointer is in names the corner, with the edges and the map's own corner counted as inside.
- `APointerOutsideTheMapNamesNoCorner`: A pointer outside the map on any side names no corner, so the card goes back where it was.
- `TheMiddleZoneIsTheMiddleThirdEachWay`: On a 1400 by 900 map the target for the middle starts a third in from the left and top and is a third as wide and as high.
- `ADropInTheMiddleZoneGoesToTheCenterAndElsewhereToItsCorner`: A drop dead center or just inside the middle zone goes to the center; one step outside any of its edges, and anywhere near the map's corners, the quarter decides.
- `ADropOutsideTheMapGoesNowhere`: A drop outside the map names no place, even level with the middle zone.
- `TheCardInTheCenterSitsInsideTheMiddleZone`: The middle of a card placed in the center is itself a point that drops into the center.
- `TheQuartersTileTheMapAndEachHoldsItsOwnSpot`: There are four corners, and a card placed at a corner's spot lies in that corner's quarter.

## ScanCompareTests

Comparing a scan with an earlier one of the same root (`ScanCompare` in Core).

- `CompareMarksGrownShrunkNewAndUnchanged`: A file that grew, one that shrank, a new one and an unchanged link each get the right change, and the folder gets their sum.
- `ClearTakesTheComparisonOffEveryNode`: Ending a comparison removes the earlier sizes from every folder and file.
- `CompareRecordsWhatIsGone`: A file that is no longer there is listed under its folder with its size, and the totals count it.
- `GoneItemsAreListedLargestFirst`: The items gone from a folder are listed largest first, and their count and bytes are totaled.
- `AFileThatWasEmptyBeforeHasGrownAndIsNotNew`: A file that existed with zero bytes is shown as grown, not as new; "no earlier size" and "an earlier size of zero" are kept apart.
- `AGoneItemKeepsBothItsSizes`: A gone file is remembered with its file size and its size on disk.
- `WhatOnlyOneScanMethodCanSeeIsNeitherGoneNorNew`: The NTFS system files, which only a file-table scan lists, are not reported as gone after a folder walk or as new after a file-table scan.
- `AMetafileNameBelowTheRootIsAnOrdinaryItem`: The same name in a folder below the root is an ordinary file and is reported as gone.
- `HardLinkPrimaryMovingBetweenScansIsNotAChange`: When two scans count a hard-linked file under different names, nothing is shown as changed.
- `HardLinkGrowthShowsWhereThePrimaryIsNow`: When such a file did grow, the growth is shown once, where the file is counted now.
- `FolderBaselineIsRebuiltFromItsChildren`: A folder's earlier size is the sum of what its children were, gone ones included.
- `ChangesListRanksByAbsoluteChange`: The Changes list puts the largest changes first whether they are growth or shrinkage, and writes shrinkage with a minus sign.

## ScanFileTests

Saved scans (`ScanFile` in Core): writing a tree to a `.sharpmap` file, reading it back, naming automatic saves and deleting a save.

- `RoundTripsTheTree`: A tree saved and loaded again has the same sizes, counts, dates, free space and hard links, and the header can be read without loading the tree.
- `ADrivesAutomaticSaveIsNamedByItsLetter`: The automatic save of drive D is `D.sharpmap`, however the root is written.
- `AFoldersAutomaticSaveIsNamedByAHashOfItsPathWithoutCaseOrTrailingBackslash`: A folder's automatic save is named by a hash of its path, the same for any case and with or without a trailing backslash, and different for another folder.
- `DeletingASaveTakesItsEarlierCopyAndNothingElse`: Deleting a saved scan removes it and its earlier copy, reports what was freed, and leaves other saves alone.
- `DeletingRefusesAFileThatIsNotAScan`: A file that is not a saved scan is not deleted.
- `BothExtensionsNameASavedScan`: `.sharpmap` and the older `.sscan` both name a saved scan, in any case and with `.prev` before them; another extension, or a file merely called sharpmap, does not.
- `TheEarlierCopyKeepsTheSavesOwnExtension`: The earlier copy of `C.sharpmap` is `C.prev.sharpmap`, and that of an old `.sscan` file stays `.prev.sscan`.
- `SavesFromBefore3TakeTheNewExtension`: In the saves folder `C.sscan` and `C.prev.sscan` are renamed to `.sharpmap` with their contents; a `D.sscan` beside an existing `D.sharpmap` is left as it is so nothing is overwritten, and other files are not touched. Two files renamed is the count returned.
- `AdoptingFromAFolderThatIsNotThereRenamesNothing`: A saves folder that does not exist gives zero and no error.

## ScanHistoryTests

How full a drive was at each scan, kept for the Changes view's timeline (`ScanHistory` in Core).

- `ALineReadsBackTheSame`: A scan written as a line of text reads back identical.
- `ALineThatCannotBeReadIsSkipped`: Empty, short, non-numeric and negative lines are left out and the good line is kept.
- `ScansAreKeptOldestFirstWhateverOrderTheyArrive`: Scans added out of order end up sorted by time.
- `AScanFromTheSameMomentReplacesTheOneThatWasThere`: Adding a scan with a time already in the history replaces that entry.
- `AFullHistoryDropsItsOldestScan`: One scan more than the limit leaves the limit, without the oldest.
- `TheRangeIsWiderThanTheSizesAndNeverEmpty`: The chart's range reaches below the lowest and above the highest size, also when every scan is the same size, and an empty history gives 0 to 1.
- `TheChartRunsLeftToRightByTimeAndUpBySize`: Scans are placed across by their time and up by their size, all inside the chart.
- `ASingleScanSitsInTheMiddle`: One scan is drawn in the middle, and no scans give no points.
- `TheDaysUntilFullFollowThePaceOfTheHistory`: 20 GB of growth in 10 days with 100 GB free gives 50 days.
- `NoPaceIsGivenWithoutADayOfHistoryOrWithoutGrowth`: One scan, less than a day of history, a drive that shrank, or no free space give no estimate.
- `AHistoryIsWrittenToItsFileAndReadBack`: A missing file reads as empty, and scans added in two goes read back in order.
- `TheSampleHistoryEndsWithTheTwoScansThatAreCompared`: The sample PC's history is in time order and its last two scans are the compared one and the one on screen, with their sizes.

## ScanSwitchTests

Matching saved scans to places for the scan switcher (`ScanSwitch` in Core).

- `SamePlace_ignores_trailing_separators_and_case`: On Windows `C:\` and `C:` are one place, as are `C:\Projects\` and `C:\Projects` and paths that differ only in case; a different drive or a folder on the drive is another place.
- `SamePlace_respects_case_where_file_names_do`: Where file names are case sensitive, `/home/Sam` and `/home/sam` are different places, and a trailing slash still does not matter.
- `SamePlace_keeps_a_bare_root`: `/` stays `/` when the trailing separator is taken off, so it equals itself and not `/home`.
- `NotScanned_lists_drives_without_a_save_in_order`: Of three drives, the ones with no saved scan are listed in the order given; a saved scan of a folder on a drive is not a scan of that drive.
- `NotScanned_is_empty_when_every_drive_has_a_save`: When each drive has a saved scan, nothing is left to offer.

## SizeFormatterTests

Byte counts as text (`SizeFormatter` in Core).

- `FormatsWithTheLargestFittingUnit`: Bytes up to 1023, then KB, MB, GB, TB and PB.
- `RoundsToTwoDecimals`: 1365 bytes is "1.33 KB".
- `StopsAtPetabytes`: An exabyte is written as "1024 PB".
- `CompactKeepsOnlyTheDigitsThatFit`: The short form has two decimals below 10, one below 100 and none above, and also stops at petabytes.
- `SignedSizesWriteTheSign`: A change in bytes is written with a plus, a true minus sign, or plus-minus for none.
- `SignedCountsWriteTheSign`: A change in a count is written the same way, with thousands grouped.

## SquarifyTests

The layout that turns sizes into the map's boxes (`Squarify` in Core).

- `SingleNodeFillsTheBounds`: One item takes the whole area.
- `AreasAreProportionalToSizes`: Items of 6, 3 and 1 get 60%, 30% and 10% of the area.
- `EveryRectStaysInsideTheBounds`: No box reaches outside the area.
- `RectsDoNotOverlap`: No two boxes overlap.
- `TotalAreaEqualsTheBounds`: The boxes together cover the whole area.
- `ZeroSizedNodesAreSkipped`: Empty items get no box.
- `EmptyBoundsEmitNothing`: An area with no width or no height gets no boxes.
- `NoNodesEmitNothing`: Nothing to lay out gives nothing.
- `FirstRowGoesAlongTheShorterSide`: The first row is laid along the shorter side, which keeps boxes closer to square.
- `BiasChangesTheFirstRowsDirection`: The orientation bias turns the first row the other way without changing the areas.
- `UsesTheRequestedMeasure`: Areas follow file size or size on disk, whichever is asked for.

## StatisticsTests

The Statistics view's report (`StatisticsReport` in Core).

- `ClassesAreDoublings`: Each size class holds sizes from a power of two up to the next: 1024 to 2047 bytes is one class.
- `TheFirstTwoClassesAreEmptyFilesAndOneByteFiles`: The first class is empty files alone, the second one-byte files, and a negative size is treated as empty.
- `AgeOfSortsAWriteTimeIntoItsClass`: Each of the seven age classes starts exactly at its limit (1, 7, 30, 365, 730 and 1825 days), and a date in the future counts as today.
- `AFileWithNoWriteTimeCountsAsOlder`: A file with no date goes in the oldest class.
- `ReportCountsFilesFoldersAndBytes`: The report has the number of files and folders, the total bytes and the largest file.
- `ReportCountsWhatIsSmallOrEmpty`: Empty folders, empty files, files under 4 KB and wasted cluster space are counted.
- `ReportFindsTheDeepestFolderAndTheMedianFile`: The deepest folder and its depth, and the median file size.
- `ReportSortsFilesIntoSizeClassesSplitByKind`: Each file lands in its size class, and each class knows its bytes per file category.
- `ReportRanksKindsAndExtensionsBySize`: Categories and extensions come largest first.
- `ReportSortsFilesIntoAges`: Each file lands in its age class, and files past two years are counted as untouched.
- `ClassFilterIsInclusiveOnBothEnds`: Clicking a size bar gives a filter that includes both ends of the class.
- `ComparisonFillsThePreviousFigures`: With a comparison, totals, size classes and extensions also have their earlier figures, including files that are gone.
- `ClassLabelsCountWithinTheirUnit`: A bar is labeled "512–1023" in bytes and "1–2" in the next unit up.
- `ClassUnitsStepEveryTenClasses`: The unit steps from B to KB to MB every ten classes and ends at PB.
- `EveryAgeFilterParsesToItsDayLimitsAndFilesOnly`: Clicking an age bar gives filter text that reads back as files only, with the same day limits the bar was counted with.
- `ExtensionTableListsEveryExtensionInPlainNumbers`: The table for export has one row per extension with plain numbers any program can read.
- `ExtensionTableAddsTheChangeWhenCompared`: With a comparison the table has a change column.

## StringsTests

The language files (`Strings` and `AppLanguages` in Core, `Strings*.resx`).

- `NeutralStringsLoad`: The English strings are in the build.
- `AMissingKeyReadsAsTheKeyInBrackets`: A key that does not exist reads as `[The_Key]`, so it is visible in the UI.
- `EveryTranslationHasTheSameKeysAndPlaceholders`: Every language file has every English key, no extra ones, and the same `{0}` placeholders in each string. The files checked must be exactly the languages the app offers.
- `AvailableLanguagesStartWithEnglish`: The language list starts with English and has no language twice.
- `LookingUpAStringUnderARegionalCultureAddsNoLanguage`: After the app has run under a regional culture such as Norwegian (Norway), or under a language with no translation such as Finnish, the language list still holds only the languages that have a file. This is the bug fixed in 2.11.2.
- `ReviewedTranslationsComeBeforeMachineMadeOnes`: English and Norwegian come before the machine-translated languages, and nothing reviewed comes after one of those.
- `EveryTranslationSaysWhetherItIsMachineMade`: Every language file says "true" or "false" for whether it is machine translated.

## SupporterKeyTests

Reading a supporter key and the list of supporters (`SupporterKey` and `SupporterList` in Core).

- `AKeyFromTheServerIsRead`: A key made by the server's PHP code is read, with its name, order and date.
- `AKeyWithoutANameIsStillAKey`: A key whose buyer gave no name is valid.
- `LineBreaksAndSpacesFromAnEmailAreIgnored`: A key broken over several lines by an email is still read.
- `AKeySignedHereIsRead`: A key signed in the test with a fresh key pair is read with that pair's public key.
- `AnotherSignersKeyIsRefused`: A key signed by anyone else is refused.
- `AChangedNameIsRefused`: Changing the name inside a key breaks its signature.
- `AnotherFormatVersionIsRefused`: A key of another format version is refused, even with its prefix swapped.
- `ASignedNoteThatIsNotASupporterIsRefused`: A correctly signed note without an order or a readable date, or that is not the expected JSON, is refused.
- `AnythingElseIsRefused`: Null, empty text, a bare prefix and nonsense are refused without an error.
- `WithoutAPublicKeyNothingIsAccepted`: With no public key, or a broken one, no key is accepted.
- `TheProjectsPublicKeyIsInPlace`: The app's source holds a valid public key, so a release cannot ship unable to read the keys people bought.
- `TheListSkipsCommentsBlanksAndRepeats`: The supporters list ignores comments, blank lines and repeated names.
- `TheListIsEmbedded`: The supporters list is in the build.

## SystemProtectionTests

What SpaceSharp refuses to delete, on each system (`SystemProtection` in Core). This is the rule behind the basket and every delete, so it is tested from both sides: a list of paths that must be protected and a list that must not.

- `WindowsKeepsWhatItNeeds`: Protected on Windows: any drive or share root, the Windows folder and everything in it, the page and hibernation files on any drive, System Volume Information and the Recycle Bin on any drive, Program Files, ProgramData and their Microsoft parts, the Users folder, a user's profile, its registry files, Documents, and the Microsoft and Store app folders under AppData. Case and the `\\?\` prefix do not matter.
- `WindowsLetsTheRestGo`: Not protected: a user's own files, Temp folders, browser cache, a Store app's temporary files, a program's or game's folder under Program Files, a vendor's files in ProgramData, Windows.old, Windows\Temp, downloaded updates, a Windows or Users folder on another drive, a file that only shares a system file's name in a subfolder, files on a share, a relative path and an empty path.
- `LinuxKeepsWhatItNeeds`: Protected on Linux: the root, /etc, /usr, /boot, /var and what is in them, /home and a user's home folder, and the swap file.
- `LinuxLetsTheRestGo`: Not protected: files in a home folder, its cache, things under /usr/local, old logs, /opt, and a path that differs in case, since names are case sensitive there.
- `TheMacRulesFollowTheSameShape`: On a Mac the system folders (in any case), a user's home and Library and the Applications folder are protected; a single app, a cache and a user's file are not.
- `ANodeIsJudgedByItsPath`: Asked about a node of the tree, the answer is the answer for its path: the root and a file under Windows are protected, a game folder and its save are not, and a merged box is not a path and is never protected.

## SystemVolumesTests

Leaving the system's own small partitions (System Reserved, EFI, Recovery) out of the drives offered for scanning (`SystemVolumes` in Core).

- `A_small_fixed_drive_is_reserved_whatever_its_label`: A fixed drive under a gigabyte is reserved with a telling label, with no label and with an ordinary one.
- `A_recovery_partition_over_a_gigabyte_is_reserved_by_its_label`: A drive of 2 or 3 GB is reserved when its label is one of the known ones; spaces around the label and its case do not matter.
- `The_limits_are_one_gigabyte_and_four`: One byte under 1 GB is reserved whatever the label and exactly 1 GB is not unless the label says so; a known label counts up to one byte under 4 GB and not at 4 GB.
- `An_ordinary_drive_is_not_reserved`: A large drive, and a 2 GB drive with an empty or ordinary label, are offered as usual.
- `A_label_alone_does_not_reserve_a_large_drive`: A 200 GB drive someone named Recovery, and a 4 GB drive named SYSTEM, are not reserved.
- `A_removable_or_network_drive_is_never_reserved`: A small USB stick or network drive is offered even with a label like EFI.

## TableExportTests

Exporting rows as CSV or as cells (`TableExport` in Core).

- `TheHeaderNamesTheColumnsAndEachItemIsARow`: The first line names the columns, each item is one line, and the header is not counted as a row.
- `CommaQuotesOnlyWhatNeedsIt`: A name containing a comma is quoted, a quote inside it is doubled, and a plain name is left bare.
- `TabNeedsNoQuotesForCommas`: With tabs between columns a comma needs no quotes; a quote still does.
- `LimitFoldersAndSeparatorsApply`: The row limit, "files only" and thousands separators all take effect together.
- `ShareIsOfTheScanTotalNotOfTheRowsListed`: The share column is of the whole scan, shown by giving a scan total that differs from the sum of the rows.
- `ShareIsBlankWhenTheScanTotalIsUnknown`: Without a scan total the share is left empty.
- `CellsHoldTheRawTextOfThePickedColumns`: The cells for a spreadsheet hold the text itself, with no quoting.
- `CellsFollowTheFoldersOptionAndTheLimit`: Cells follow "files only" and the row limit.
- `CellsAndRenderAgreeOnTheRows`: The cells and the CSV text have the same rows in the same order.
- `ColumnsOfKeepsTheWrittenOrder`: Columns are always written in one fixed order, whatever order they were picked in.
- `NumberColumnsAreTheOnesThatCount`: The five numeric columns are marked as numbers and the five text columns are not.
- `FileStemDropsWhatAFileNameCannotHold`: A suggested file name loses characters a file name cannot have, and spaces and dots at its ends.
- `ByteCountIsTheSizeOfTheWrittenFile`: The size shown before exporting equals the size of the file that is written, for four combinations of options.
- `ByteCountStopsWhenCancelled`: Working out that size can be cancelled.

## TestsDocumentTests

This document.

- `EveryTestHasALineInTheTestsDocument`: Every test in the test project has a line in this file under its class.
- `EveryLineInTheTestsDocumentNamesARealTest`: Every line in this file names a test that exists, so a removed or renamed test does not leave a stale line behind.
- `EveryLineSaysSomething`: Every line has an explanation after the test's name, not only the name.

## TreeColumnsTests

The Tree view's columns: their order and widths, what a press on the header row takes hold of, and how they are saved (`TreeColumns` in Core).

- `TheColumnsStartInOrderWithTheShareNextToTheName`: A new table has name, share, size, files, folders and modified, in that order.
- `TheShareColumnTakesTheRoomTheOthersLeave`: The share column gets all the width the other columns do not use, so the table fills its width exactly.
- `InANarrowTableTheNameGivesWayBeforeTheShareBar`: When the table is too narrow, the name column shrinks and the share column keeps its narrowest width.
- `BeforeTheFirstLayoutEveryColumnHasItsOwnWidth`: With no table width known yet, each column reports the width it was given.
- `AResizeStaysBetweenTheNarrowestAndTheWidest`: A width asked for below the narrowest or above the widest is brought into range, and asking for the same width again changes nothing.
- `AResizeLeavesTheShareBarItsRoom`: A column cannot be dragged so wide that the share column drops below its narrowest.
- `TheShareColumnHasNoWidthToSet`: Resizing the share column itself does nothing.
- `AnEdgeLeftOfTheShareColumnResizesTheColumnBeforeIt`: A press on the gap after the name column takes hold of the name column, and dragging right widens it.
- `AnEdgeRightOfTheShareColumnResizesTheColumnAfterIt`: Right of the share column a gap belongs to the column after it, and dragging right narrows that column.
- `TheMiddleOfAHeaderIsNoEdge`: A press away from every gap takes hold of no edge.
- `APointBelongsToTheColumnItIsOver`: A point in the header row maps to its column, and points outside the table map to the first or the last.
- `AColumnDropsBeforeTheFirstColumnWhoseMiddleIsPastThePointer`: The gap a dragged column lands in follows the middles of the columns.
- `MovingAColumnPutsItInTheGapAndKeepsTheOthersInOrder`: A moved column lands in the chosen gap and the rest keep their order.
- `TheGapsOnEitherSideOfAColumnLeaveItWhereItIs`: Dropping a column on either of its own edges changes nothing.
- `TheDropMarkIsDrawnInTheMiddleOfAGapAndAtTheEdges`: The mark for a drop sits in the middle of a gap, and on the table's edge for the first and last gaps.
- `TheColumnsComeBackFromTheirText`: An order and widths written to text read back the same.
- `TheTextDoesNotDependOnTheLanguage`: The saved text is the same under a language that writes decimals with a comma.
- `TextThatCannotBeReadStillGivesAWholeTable`: Unknown names, repeated columns and broken widths are skipped, and missing columns are added at the end.
- `ResetPutsEveryColumnBack`: Reset restores the first order and widths.

## UiLooksTests

The window looks from Settings: the colors of the app around the map (`UiLooks` in Core).

- `ThereAreSixLooksPerThemeEachOfTheRightTheme`: The dark theme has its six looks and the light theme its six, in the order Settings shows them.
- `TheDefaultLooksAreTheFirstOfEachTheme`: Graphite and Paper, the defaults, come first in their themes.
- `ALookIsFoundByNameWithoutCaseWithinItsTheme`: A look is found by its name in any case.
- `AnUnknownNameOrOneFromTheOtherThemeGivesTheThemesDefault`: An unknown name, no name, or a dark look's name while the light theme is on gives that theme's default.
- `EveryColorOfEveryLookIsAHexColor`: Every look, the secret Gold one included, has all its colors written as `#RRGGBB`.
- `TheScrimIsTheBackgroundMadeTranslucent`: The dimming behind a dialog is the look's background with an alpha in front, stronger on dark looks.

## VsCodeExtensionsTests

Telling which version of the SpaceSharp extension Visual Studio Code has (`VsCodeExtensions` in Core), from the names in its extensions folder. The tests pass the names and the environment in, so they give the same answer on every PC.

- `The_extensions_folder_is_under_the_users_own_folder`: The folder is `.vscode/extensions` under USERPROFILE on Windows and HOME elsewhere, and unknown when that variable is not set.
- `Nothing_is_installed_when_no_folder_is_the_extensions`: An empty folder, other extensions, a name that only starts alike and a name with no version all mean not installed.
- `The_installed_version_is_the_newest_of_the_extensions_folders`: With several versions left on disk the newest one counts, whatever the case of the folder name.
- `A_folder_marked_obsolete_does_not_count`: A version VS Code lists in its .obsolete file is skipped, all of them listed means not installed, and a damaged file hides nothing.
- `A_version_is_read_from_a_folder_name_with_a_system_after_it`: A name that ends in a system such as win32-x64 still gives its version, and one with a word for a version gives none.
- `Older_means_installed_and_below_what_the_app_carries`: Only an installed version below the app's is older; equal, newer, not installed and an unreadable app version are not.

## VsCodeLocatorTests

Finding Visual Studio Code's command-line launcher for the bundled extension (`VsCodeLocator` in Core). The tests pass the environment variables in, so they give the same answer on every PC.

- `Windows_looks_on_the_path_first_then_where_the_installers_put_it`: The folders of PATH come first, in order, then the per-user install under LOCALAPPDATA and the all-users install under Program Files; a trailing backslash on a folder is not doubled.
- `Windows_lists_a_folder_once_whatever_its_case`: The same folder written twice in PATH in different case gives one candidate.
- `Mac_looks_inside_the_app_bundle`: After PATH come the app in /Applications and the one in the user's own Applications folder.
- `Linux_looks_on_the_path_and_in_the_package_locations`: After PATH come /usr/bin, the package's own folder and the snap folder, and a place already named by PATH is not listed twice.
- `Missing_variables_leave_only_the_fixed_places`: With no variables set, Windows has no candidates, Linux has its three fixed places and a Mac has the app in /Applications.

## WhatsNewTests

Turning release notes into the text shown in the update and What's new windows (the text helpers in `UpdateWindow` in the app).

- `StripsMarkdownAndStopsAtDownloads`: Markdown marks, tables and links are removed, headings become capitals, and everything from "Downloads" on is dropped.
- `CutsLongNotesWithAnEllipsis`: Notes longer than the limit are cut after that many lines, with an ellipsis on a line of its own.
- `NotesAreSplitIntoHeadingsBulletsAndText`: The notes are split into headings, bullets and paragraphs, with no empty block.
- `ABulletLeadsWithItsFirstSentence`: A bullet's first sentence is shown strong and the rest plain; a version number and the ellipsis get kinds of their own.
- `ALongOneSentenceBulletLeadsWithItsFirstClause`: A long bullet of one sentence leads with its first clause, and a short one stays whole.
- `AParagraphLeadsWithItsFirstSentence`: A paragraph is split after its first sentence.
- `NoNotesGiveNoBlocks`: No notes, or only spaces, give no blocks.
- `EmptyNotesGiveNull`: No notes, or only spaces, give no text.
- `SectionsBetweenKeepsEveryReleaseAfterTheInstalledOne`: Of a changelog, the releases after the installed one up to the new one are kept, newest first, without "Unreleased".
- `SectionsBetweenReadsVersionsAsNumbersNotText`: 2.10.0 is newer than 2.9.0, which text sorting would get wrong.
- `SectionsBetweenGivesNullWhenNothingIsInRange`: The same version, or a range that runs backward, gives nothing.
- `SpansReleasesOnlyWhenMoreThanOneStepBehind`: "Several releases" is said only when the installed version is more than one release behind, and never for an unknown version.
- `ShortVersionDropsAZeroPatch`: 2.0.0 is shown as "2.0" and 2.0.1 in full.
- `HighlightsAreTheSectionHeadingsWithoutTheHousekeeping`: The highlights are the notes' section headings, up to four, leaving out "Fixes" and "Under the hood".
