# Choosing a TKCode.Arc component

For each component and block of TKCode.Arc 1.1.0, by group as in [components.md](components.md): its page, what it
is for, and the nearby components to choose instead, with when. Use it after components.md has given you a shortlist:
read the sections of those classes (search for `` #### `ClassName` ``), settle on one, then read that component's page
for its usage and API reference. Each list comes from the "Related" section of the component's page.

## Components

### Buttons

#### `Button`

[Button](https://docs.tkcode.si/components/button.md): The default button for one action, in primary, secondary, ghost and danger weights, three sizes and a loading state that keeps its width.

Choose instead:

- `ActionButton`: A submit should show a pending word and a result word on the button
- `SplitButton`: One default action sits next to two to five close alternatives
- `ButtonGroup`: Several actions act on the same object and share one surface
- `ConfirmMorph`: A destructive action should ask for confirmation in place
- `HoldToConfirm`: A destructive action needs a deliberate press that cannot be triggered by accident
- `SegmentedControl`: The control shows a choice that stays selected, such as a view mode

#### `ActionButton`

[Action button](https://docs.tkcode.si/components/action-button.md): A submit button that shows the work on itself: a pending word and a spinner while the task runs, then a success word with a check, then back to idle.

Choose instead:

- `Button`: The action has no result word, or it shows a spinner while the request runs
- `SplitButton`: One default submit sits next to a menu of close alternatives
- `CopyButton`: The action copies a value and the confirmation is an inline word
- `ConfirmMorph`: A destructive action should ask a question in place before it runs
- `HoldToConfirm`: A destructive action needs a deliberate press that cannot be triggered by accident
- `ButtonGroup`: Several related actions on one object share a single surface

#### `ActionSwap`

[Action swap](https://docs.tkcode.si/components/action-swap.md): One pill that cycles through related states, such as Follow and Following, changing its width, tone, icon and letters in place.

Choose instead:

- `ActionButton`: One save or publish ends in a success tick and a reset timer
- `Button`: The label never changes state
- `ThemeSwitcher`: The action switches between light and dark
- `ConfirmMorph`: A destructive action should ask a question in place

#### `SplitButton`

[Split button](https://docs.tkcode.si/components/split-button.md): A primary action with a menu of nearby alternatives.

Choose instead:

- `DropdownMenu`: All options are equal and none is the default
- `Button`: There is one action and nothing to choose
- `ButtonGroup`: Several related actions sit side by side without a default
- `FloatingButtonGroup`: Icon actions float over a canvas or a selection
- `SegmentedControl`: A value stays selected, such as a period or a view

#### `ButtonGroup`

[Button group](https://docs.tkcode.si/components/button-group.md): Related actions joined into one surface with hairline dividers: a hover highlight glides between segments, the pressed one answers in place, and an attached menu can close the row.

Choose instead:

- `SegmentedControl`: The choice stays selected, such as a view mode
- `SplitButton`: One default action is more important than its nearby alternatives
- `Button`: A single action stands alone on the surface
- `Tabs`: The segments switch between panels of content
- `FloatingButtonGroup`: The actions are separate floating buttons rather than one joined surface
- `ExpandingButtonGroup`: Compact icon buttons should reveal their labels on focus
- `DropdownMenu`: The actions form a long list that does not fit in a row

#### `FloatingButtonGroup`

[Floating button group](https://docs.tkcode.si/components/floating-button-group.md): A small tray of actions that floats over a canvas, document, chart or map, with one highlight that morphs from button to button.

Choose instead:

- `ButtonGroup`: Related actions belong on one bordered surface in a page header or a form footer
- `ExpandingButtonGroup`: Compact icon actions on a card or a message should reveal their labels on focus
- `SegmentedControl`: A choice stays selected, such as a view mode, an alignment or a period
- `DropdownMenu`: Actions overflow the tray and can wait behind one trigger
- `SplitButton`: One primary action has alternatives in a menu
- `Button`: There is one action with no state

#### `ExpandingButtonGroup`

[Expanding button group](https://docs.tkcode.si/components/expanding-button-group.md): Icon buttons in a compact group: the one you point at or focus grows to reveal its label while its neighbours slide aside, and an action confirms in place.

Choose instead:

- `SegmentedControl`: One option stays selected, such as a view or a filter
- `Button`: One or two actions have room for their labels
- `ButtonGroup`: Related actions need visible labels joined into one surface
- `FloatingButtonGroup`: Separate soft buttons with labels that stay visible in a tray
- `ActionButton`: One submit needs its own pending and success states
- `DropdownMenu`: There are more than about six commands, or the commands need full text

#### `CopyButton`

[Copy button](https://docs.tkcode.si/components/copy-button.md): Copy a value with immediate confirmation.

Choose instead:

- `SplitButton`: Copy is the primary action and the alternatives are formats or variants of the same value
- `CodeBlock`: The copied text is a code sample that already shows its own copy control
- `Input` (`IsReadOnly`): The value must stay selectable and readable in full, with a copy action beside it
- `ActionButton`: The action sends or saves something and needs a pending and success state
- `DropdownMenu`: Copying is one of several row commands that belong in a menu

#### `IconMorph`

[Icon morph](https://docs.tkcode.si/components/icon-morph.md): Icons that morph between states: menu to close, play to pause, copy to check, and more.

Choose instead:

- `CopyButton`: The action copies a value and should confirm the copy in place
- `ThemeSwitcher`: A light and dark choice needs a visible label
- `Button`: The icon needs a name, a state and a pressed or focus treatment
- `ExpandingButtonGroup`: Several icon actions should reveal their labels on focus
- `DropdownMenu`: One trigger opens a list of actions rather than showing a state
- `ArcIcons` glyphs: The icon never changes state

#### `ConfirmMorph`

[Confirm morph](https://docs.tkcode.si/components/confirm-morph.md): A destructive button that morphs into an inline confirmation, a spinner, and a result with undo.

Choose instead:

- `Dialog`: The consequence needs several lines, a list of affected items or a typed name
- `ActionButton`: The action is safe and asynchronous, and no question should come first
- `HoldToConfirm` (Gestures): A single hold is the whole interaction and the action must never fire on a tap
- `DropdownMenu` (Menus): The row or toolbar offers several commands and none is the default
- `CopyButton`: The action copies a value to the clipboard and shows the result in place
- `ButtonGroup`: Several buttons form one toolbar and none of them needs its own question

#### `ThemeSwitcher`

[Theme switcher](https://docs.tkcode.si/components/theme-switch.md): A button that flips the whole window between light and dark, with four styles of page transition.

Choose instead:

- `Button`: The action does not change the theme
- `UserMenu`: The theme choice includes system or lives in an account menu
- `SegmentedControl`: Light, dark and system are visible named options in a settings page
- `RadioCards`: Each appearance option needs its own description in a settings page
- `Switch`: A single on or off setting that does not change the whole window
- `IconMorph`: A two-state icon that is not the theme

### Gestures

#### `HoldToConfirm`

[Hold to confirm](https://docs.tkcode.si/components/hold-to-confirm.md): Confirm a destructive action by holding, not tapping.

Choose instead:

- `Button` / `ActionButton`: The action is safe, reversible or common, and one click is enough
- `ConfirmMorph`: The button should ask in place, with a Cancel path or a countdown, before it acts
- `Dialog`: The consequences must be read, or the action affects several records at once
- `SwipeActions`: The action belongs to one row in a touch list such as an inbox or an order queue
- `Select` / `Combobox`: The person chooses a value from a set instead of committing an action
- `Toast`: The action already ran and the result should be reported without blocking the page

#### `SwipeActions`

[Swipe actions](https://docs.tkcode.si/components/swipe-actions.md): Reveal row actions with a swipe, or from the same actions in a menu.

Choose instead:

- `ContextMenu` / `DropdownMenu`: The primary input is a mouse, or the row has many actions
- `ReorderableList`: The person changes the order of the rows by dragging them
- `Table`: The data has columns, sorting or a large number of rows
- `HoldToConfirm`: One destructive action needs a deliberate hold, outside a list
- `Dialog`: The consequences must be read before the action runs
- `Toast`: An action ran and the result should be reported with an undo

#### `Reactions`

[Reactions](https://docs.tkcode.si/components/reactions.md): Acknowledge a post in one tap, with counts that roll.

Choose instead:

- `CommentThread`: The response needs words, and the comment should keep its author and time
- `ChatThread`: The conversation is a sequence of messages between people
- `Badge`: The number is fixed and the viewer cannot change it
- `Select` / `MorphSelect`: The person picks one value from a list
- `SwipeActions`: The action belongs to one row in a touch list
- `Slider`: The person sets a quantity on a scale

### Menus

#### `DropdownMenu`

[Dropdown menu](https://docs.tkcode.si/components/dropdown-menu.md): A menu of commands behind a labelled trigger button: choosing an item runs an action and closes the menu.

Choose instead:

- `ContextMenu`: The actions belong to one object and should open at the pointer
- `SplitButton`: One action is the default and the menu holds the alternatives
- `ButtonGroup`: The commands are a row of related buttons rather than a hidden list
- `UserMenu`: The menu is the account behind the avatar, with identity and theme
- `Select` / `Combobox`: The menu picks a value that feeds a form
- `MenuSurface`: You need a menu on a control that is not a dropdown trigger

#### `ContextMenu`

[Context menu](https://docs.tkcode.si/components/context-menu.md): A right-click or long-press menu of the actions for one object, opened at the pointer or under the target.

Choose instead:

- `DropdownMenu`: The actions need a labelled trigger that people can see and find
- `SwipeActions`: Touch-first rows reveal their actions by a swipe
- `SplitButton`: One action is the default and the menu holds the alternatives
- `UserMenu`: The menu belongs to the account behind the avatar in the top bar
- `Dialog`: A destructive row must be confirmed before anything is removed
- `MenuSurface`: You need a menu on a control without the right-click gesture, or from code

#### `UserMenu`

[User menu](https://docs.tkcode.si/components/user-menu.md): Your account, settings, theme, and sign out behind the avatar. Opens as a bottom sheet on phones.

Choose instead:

- `DropdownMenu`: The commands are not about the account and need a labelled trigger
- `ThemeSwitcher`: A light and dark switch stands alone, outside an account
- `Avatar`: A picture or initials identify a person in a list or a header
- `ContextMenu`: The actions belong to one object and open at the pointer
- `Drawer`: Account settings need a full side panel with forms, not a short menu
- `Dialog`: A sign-out or account change needs a confirmation before it runs

### Text fields

#### `Input`

[Input](https://docs.tkcode.si/components/input.md): The text box for a short typed value, with its label, helper text and error row built in.

Choose instead:

- `Textarea`: The text runs over several lines or people paste paragraphs
- `PasswordField` / `PasswordStrength`: The value is a secret, or a new password with rules
- `SearchField` / `ExpandingSearch`: The text filters or searches instead of being saved
- `NumberField` / `MoneyInput` / `PhoneInput`: The value is a number, an amount or a phone number that needs parsing
- `TagInput` / `MentionInput`: The value is a list of tokens or text with @mentions
- `InlineEdit`: A title or a name is renamed where it is shown
- `Field` + `FieldFrame`: You build your own editor or trigger and want it to match the other fields

#### `Textarea`

[Textarea](https://docs.tkcode.si/components/textarea.md): A multiline field for notes, descriptions, and longer text.

Choose instead:

- `Input`: The value is one line, such as a name, an email or a subject
- `RichTextEditor`: The text needs headings, lists, links or emphasis
- `InlineEdit`: A title or a short description is renamed where it is shown
- `TagInput`: The value is a list of short tokens such as tags or recipients
- `PasswordField` / `PasswordStrength`: The value is a secret
- `SearchField`: The text filters a list instead of being saved

#### `PasswordField`

[Password field](https://docs.tkcode.si/components/password-field.md): A masked Input for a password or secret that already exists, with a reveal toggle inside the field.

Choose instead:

- `PasswordStrength`: The person sets a new password and needs to see its strength and rules
- `Input`: The value is not secret, or a secret must be read back and copied
- `SearchField`: The text is a query that filters content on the page
- `CopyButton`: A generated value is shown read-only and the person copies it
- `Textarea`: The value is a long text, not a short secret

#### `PasswordStrength`

[Password strength](https://docs.tkcode.si/components/password-strength.md): Show how strong a new password is while it is typed.

Choose instead:

- `PasswordField`: The person signs in with a password they already have
- `Input`: The value is text that is not secret, such as a name or a key label
- `Progress`: A measured value, such as an export or upload, needs a bar
- `Field` + `FieldFrame`: You build your own editor and want the same label, frame and message rows
- `Textarea`: A long note or a description is written as several lines
- `Button`: The form needs a submit action; use `IsDefault="True"` for Enter

#### `SearchField`

[Search field](https://docs.tkcode.si/components/search-field.md): A search box that narrows the items already on the view as people type, with a clear button that does not shift the toolbar.

Choose instead:

- `ExpandingSearch`: The search lives in a header or toolbar and opens only when used
- `FilterToolbar`: The search sits with other filters, sort options or view switches
- `Combobox`: The chosen value is saved in a form, not a query
- `Input`: The text is a name, a title or a value rather than a query
- `Textarea`: The query needs several lines, such as a question for an assistant
- `Select`: The person chooses one option from a fixed list instead of typing

#### `ExpandingSearch`

[Expanding search](https://docs.tkcode.si/components/expanding-search.md): An icon that morphs into a search field with results beneath it.

Choose instead:

- `SearchField`: The search filters a table, a list or a page in place
- `Combobox` / `Select`: The chosen value is stored as a field of a form
- `DropdownMenu`: A short fixed list of actions or options is always visible in a menu
- `Input`: A single-line value is typed and saved, not searched
- `CommandPalette` block: The person runs commands with keyboard shortcuts across the app
- `Breadcrumb`: The person needs to see where they are and move up the hierarchy

#### `InlineEdit`

[Inline edit](https://docs.tkcode.si/components/inline-edit.md): Rename in place: the text becomes a field without moving.

Choose instead:

- `Input`: The field is always visible, has a label, and is saved with other fields
- `Textarea`: The text is a long body that people write and review before saving
- `NumberField` / `MoneyInput`: The value is a number or an amount that needs parsing and formatting
- `Select` / `Combobox`: The value is one of a known list of options
- `ExpandingSearch`: The person searches for a record or a page from a header

### Special inputs

#### `NumberField`

[Number field](https://docs.tkcode.si/components/number-field.md): Enter a bounded number with clear increment controls.

Choose instead:

- `Slider`: The person judges a position within a range and the exact figure matters less
- `MoneyInput`: The number is an amount with a currency code and minor units
- `ScrubInput`: Many numeric values in a dense panel are adjusted by dragging
- `Input`: The value is an identifier or code, not a quantity
- `Select` / `Combobox`: The value is one of a fixed list of options

#### `MoneyInput`

[Money input](https://docs.tkcode.si/components/money-input.md): A currency field with live grouping, stable width, rolling digits, and minor-unit output.

Choose instead:

- `NumberField`: The number is a quantity, a count or a value with a unit, not money
- `ScrubInput`: A numeric setting is adjusted by dragging it in a dense panel
- `Slider`: The person picks a value across a range and the exact figure matters less
- `Input`: The value is an identifier or free text that happens to contain digits
- `Select` / `Combobox`: The person chooses a priced item or record from a list

#### `PhoneInput`

[Phone input](https://docs.tkcode.si/components/phone-input.md): A phone field with a country picker, formatting as you type, and E.164 output.

Choose instead:

- `Input`: The value is free text, an identifier or a URL and has no country or calling code
- `Select` / `Combobox`: The person chooses one value from a known list, and the list is not a set of countries
- `NumberField` / `MoneyInput`: The value is a quantity or an amount that you format and round
- `SearchField`: The text filters or searches content instead of being saved as a contact detail
- `Field` + `FieldFrame`: You build your own editor and want the same label, frame and message rows

#### `ScrubInput`

[Scrub input](https://docs.tkcode.si/components/scrub-input.md): A Figma-style number field: drag the label to scrub, or type values, units, and arithmetic.

Choose instead:

- `NumberField`: The number is a form value that people step with buttons, such as a quantity
- `Slider`: People choose a place on a range, and the exact figure matters less than the position
- `MoneyInput`: The value is an amount of money with a currency and rounding rules
- `DataGrid`: The numbers are rows and columns in a table rather than a few fields in a panel
- `Input`: The value is text with no numeric meaning

#### `TagInput`

[Tag input](https://docs.tkcode.si/components/tag-input.md): Turn short text values into removable tags.

Choose instead:

- `Input`: The value is one line of text, not a list
- `MultiSelect`: The values come from a fixed list and people choose several
- `Combobox`: The list is long, and people search it before they choose
- `ChipGroup`: The chips are filter facets over a result set
- `MentionInput`: @people or #channel references sit inside running text
- `Textarea`: The text runs over several lines or people paste paragraphs
- `MoneyInput` / `NumberField`: The value is an amount or a number that needs parsing

#### `MentionInput`

[Mention input](https://docs.tkcode.si/components/mention-input.md): A textarea with @people and #channel mentions that act as single tokens, with suggestions at the caret.

Choose instead:

- `Textarea`: The text is several lines of plain text with no people or channels to reference
- `Input` / `SearchField`: The value is one line, such as a name or a search query
- `TagInput`: The values are a list of chips that stand apart from the sentence
- `Select` / `Combobox`: The person must pick one value from a full list rather than mention it in text
- `Field` + `FieldFrame`: You build your own editor and want the same label, frame and message rows

#### `ShortcutRecorder`

[Shortcut recorder](https://docs.tkcode.si/components/shortcut-recorder.md): Record key combinations into key caps, with conflict warnings, Kbd, and a searchable cheatsheet.

Choose instead:

- `Input`: The value is text, such as a macro name or a note
- `SearchField`: The person types text that filters a list or a menu
- `Button`: The shortcut runs a command, and the command needs its own control
- `Field` + `FieldFrame`: You build your own editor and want the same label, frame and message rows

### Selects

#### `Select`

[Select](https://docs.tkcode.si/components/select.md): The dropdown field for one value from a short, fixed list, with a label and a keyboard friendly menu.

Choose instead:

- `Combobox`: The list is long, or people type to find the value
- `MultiSelect`: Several values are picked and shown as chips
- `MorphSelect`: The trigger should grow into the list, or the options need icons, meta text or groups
- `SegmentedControl`: Two to four options should always be visible
- `RadioCards`: Each option needs its own description before the person chooses
- `DropdownMenu`: The menu runs actions instead of storing a value

#### `Combobox`

[Combobox](https://docs.tkcode.si/components/combobox.md): Search and select from a list without leaving the field.

Choose instead:

- `Select`: The list is short and fixed, and people do not need to type
- `MultiSelect`: Several values are chosen and each stays visible as a token
- `ChipGroup`: A few facets are switched often and every option should stay visible
- `ExpandingSearch`: The search opens results to read or navigate, not to set a field
- `Input`: The value is free text rather than one of the items
- `TagInput`: People create their own tags instead of picking existing options

#### `MultiSelect`

[Multi-select](https://docs.tkcode.si/components/multi-select.md): A dropdown field for several values from a fixed list, shown as chips inside the field.

Choose instead:

- `ChipGroup`: All options should stay visible and a few facets are toggled
- `TagInput`: People create free values, such as tags or recipients
- `Select`: One value from a short list in a form
- `Combobox`: One value from a long list that people search
- `Checkbox` / `Switch`: Each setting is an independent yes or no
- `DropdownMenu`: The menu runs actions instead of storing values

#### `MorphSelect`

[Morph select](https://docs.tkcode.si/components/morph-select.md): A select whose trigger grows into the list, with a gliding highlight and type-ahead.

Choose instead:

- `Select`: A classic labelled field with a fixed list fits the form
- `Combobox`: People type to find a value, or the list is long and remote
- `MultiSelect`: Several values are chosen and each stays visible as a token
- `DropdownMenu`: The menu runs commands such as Rename or Archive
- `SegmentedControl`: Two to four options should all be visible at once
- `ChipGroup`: A few facets are switched often and every option stays visible

#### `ChipGroup`

[Chip group](https://docs.tkcode.si/components/chip-group.md): Filter by a few facets with chips that morph as you pick them.

Choose instead:

- `MultiSelect`: The selected values must fit in a compact field or toolbar slot
- `Checkbox`: Each option is a yes or no answer in a form, with its own validation
- `SegmentedControl`: People choose one view or mode out of two to four
- `Select`: One value from a short list in a form
- `Combobox`: One value from a longer list that people type to find
- `TagInput`: People create their own tags instead of picking existing options

### Toggles

#### `RadioCards`

[Radio cards](https://docs.tkcode.si/components/radio-cards.md): Selectable option cards with a sliding selection ring, price and description slots, and radio keyboard behavior.

Choose instead:

- `RadioGroup`: The options are short text, with no price or description
- `SegmentedControl`: The choice switches a view and is not saved as a value
- `Select` / `Combobox`: The list is long or needs filtering
- `BillingToggle`: The choice is a billing period with a savings note
- `Checkbox`: More than one option can be on at once

#### `BillingToggle`

[Billing toggle](https://docs.tkcode.si/components/billing-toggle.md): A monthly and yearly switch with a savings badge and prices that roll to the new amount.

Choose instead:

- `SegmentedControl`: The options switch a view, a filter or a layout and carry no price or saving
- `RadioGroup`: The options need a description or a vertical layout
- `RadioCards`: Each option is a plan with its own price, features and an unavailable reason
- `Switch`: A single setting takes effect at once
- `Select` / `Combobox`: The list is long, or the options are not a short fixed set
- `Checkbox`: The person chooses several independent items, not one period

#### `Checkbox`

[Checkbox](https://docs.tkcode.si/components/checkbox.md): A labelled yes or no choice in a form, applied when the form is saved, with an indeterminate state for partly selected groups.

Choose instead:

- `Switch`: A single setting takes effect when the person changes it
- `RadioGroup`: Exactly one option from a set is chosen
- `RadioCards`: Exactly one plan is chosen, and each option needs a price and a description
- `ChipGroup`: A row of filters is toggled often above a list or a table
- `BillingToggle`: A billing period is chosen with a savings note
- `SegmentedControl`: The options switch a view without a choice of value to save

#### `RadioGroup`

[Radio group](https://docs.tkcode.si/components/radio-group.md): Choose one option from a visible set.

Choose instead:

- `RadioCards`: Each option needs a price, a meta line or an icon, and the cards compare well side by side
- `SegmentedControl`: Two to five short views of the same content switch at once
- `Checkbox`: The person may select several options, or one option is a yes or no setting
- `Select`: The list is long, or the options are many items such as countries or teams
- `Switch`: A single setting takes effect at once with no group

#### `Switch`

[Switch](https://docs.tkcode.si/components/switch.md): A tactile toggle for settings that take effect immediately.

Choose instead:

- `Checkbox`: The value is saved with a form or a submit button
- `SegmentedControl`: The choice is one of a few named views of the same content
- `RadioGroup`: The choice is one option from a set, with descriptions
- `Button`: The control runs an action now rather than setting a state

#### `SegmentedControl`

[Segmented control](https://docs.tkcode.si/components/segmented-control.md): Switch between a small set of related views.

Choose instead:

- `RadioGroup`: Options need a description each, or a vertical list suits the form
- `RadioCards`: Options need a price, a meta line or an icon on a card
- `Tabs`: Each option opens a whole panel of content with its own navigation
- `Select`: The options are many, or they do not fit a short row
- `Switch`: One setting takes effect at once and has no alternative values
- `BillingToggle`: The choice is a monthly or yearly billing period with savings notes

#### `ToggleGroup`

[Toggle group](https://docs.tkcode.si/components/toggle-group.md): A row of toggle buttons for one choice or for several independent options.

Choose instead:

- `SegmentedControl`: The choice switches the view beside it
- `Switch`: One setting is on or off
- `RadioGroup`: Each option needs a label and a description
- `ChipGroup`: Many filters wrap across several lines

#### `Rating`

[Rating](https://docs.tkcode.si/components/rating.md): A simple, accessible way to capture a numeric opinion.

Choose instead:

- `Slider`: The value is continuous or has many steps
- `Reactions`: People react to content with emoji and counts
- `RadioGroup`: The options are named choices, not a scale
- `SegmentedControl`: The choice switches the view beside it

### Sliders

#### `Slider`

[Slider](https://docs.tkcode.si/components/slider.md): Pick a value or a range on a track that follows your finger.

Choose instead:

- `ElasticSlider`: One physical setting, such as volume or brightness, with detents and a stretch at the limits
- `NumberField`: The person must type or step an exact number with bounds and a unit
- `MoneyInput`: The value is an amount of money that needs a currency and parsing
- `Select` / `SegmentedControl`: The choice is one of a short fixed list of options
- `DateRangePicker`: The range is a span of dates rather than numbers
- `Progress`: The value is shown to the person and the application sets it

#### `ElasticSlider`

[Elastic slider](https://docs.tkcode.si/components/elastic-slider.md): A slider that stretches like rubber past its ends, with a swaying value tag and detents the thumb clicks into.

Choose instead:

- `Slider`: The setting sits in a form, the value is a range, or many sliders repeat in one view
- `NumberField`: The person must type or step an exact number, with a unit and bounds
- `ScrubInput`: The value is a number changed by dragging on the label itself, without a track
- `Progress`: The value is shown to the person and the application sets it
- `Switch`: The setting has two states and no intermediate values

#### `RangeHistogramSlider`

[Range histogram slider](https://docs.tkcode.si/components/range-histogram-slider.md): A price range over a live histogram of the data, lighting the bars inside the range and settling on bar edges.

Choose instead:

- `Slider`: The range has no data to show, or there is one value
- `RulerSlider`: One value needs fine control on a scale
- `ElasticSlider`: One value is set by feel
- `NumberField`: The person must type an exact number

#### `RulerSlider`

[Ruler slider](https://docs.tkcode.si/components/ruler-slider.md): A tape of ticks that slides under a fixed needle, with momentum, snapping, and a rolling readout.

Choose instead:

- `Slider`: The position on the whole range matters, or the row is tight
- `RangeHistogramSlider`: The value is a range over data
- `NumberField`: The person types or steps an exact number
- `ScrubInput`: The number is changed by dragging on its label

### Pickers

#### `Calendar`

[Calendar](https://docs.tkcode.si/components/calendar.md): Browse dates in a clear, compact month view.

Choose instead:

- `DatePicker`: A form needs one date in a field with a label, description and error row
- `DateRangePicker`: The person picks a start and an end, often with presets such as "Last 30 days"
- `TimePicker`: The value is a time of day, or the time is paired with a date
- `DataGrid`: The dates belong to many records that need sorting and columns
- `Select`: The choices are named options rather than days

#### `DatePicker`

[Date picker](https://docs.tkcode.si/components/date-picker.md): A date field: type a date or pick it from a calendar popup, with the same label and error rows as the other fields.

Choose instead:

- `Calendar`: The month is the content, and the person compares several days on the page
- `DateRangePicker`: The person picks a start and an end, often with presets such as "Last 30 days"
- `TimePicker`: The value is a time of day, or the date needs a time as well
- `Select` / `SegmentedControl`: The choice is one of a few named periods rather than a date
- `Input`: The text is an identifier or prose, not a date that must be parsed

#### `DateRangePicker`

[Date range picker](https://docs.tkcode.si/components/date-range-picker.md): A range picker that grows from its trigger into two months with presets and a stretching range highlight.

Choose instead:

- `DatePicker`: The value is one day, such as a due date or a birth date
- `Calendar`: The month must stay visible for scanning, such as availability
- `TimePicker`: The value is a time of day, such as a shift start
- `Select`: The choices are a short fixed list of named periods, with no custom span
- `Field` + `FieldFrame`: You build your own trigger that should share the label and message rows

#### `TimePicker`

[Time picker](https://docs.tkcode.si/components/time-picker.md): A time-of-day field that picks from an evenly spaced list, every 15 minutes by default, shown in the person's culture.

Choose instead:

- `DatePicker`: The value is a day, and a time is stored separately or joined in code
- `DateRangePicker`: The value is a span of whole days
- `Select`: The choices are a short list of named times or periods
- `Input`: People must type a value that the list cannot express, with a validation rule
- `NumberField`: The value is a duration in minutes, not a time of day

#### `ColorPicker`

[Color picker](https://docs.tkcode.si/components/color-picker.md): A swatch that grows into a picker with format morphing, eyedropper, saved swatches, and contrast readout.

Choose instead:

- `SegmentedControl` / `RadioGroup`: The person chooses one of a few fixed colors or themes
- `Input`: The color is typed or pasted and never tuned in an area
- `ChipGroup`: The colors are presets that filter or tag a list
- `Slider`: A single numeric channel, such as opacity, is the only thing to set
- `DatePicker`: The value is a date rather than a color, in the same form layout

### Editors

#### `RichTextEditor`

[Rich text editor](https://docs.tkcode.si/components/rich-text-editor.md): A lightweight editor with markdown shortcuts, a floating toolbar, a slash menu, and HTML and markdown output.

Choose instead:

- `Textarea`: The text is plain and runs over several lines, with no bold, lists or blocks
- `MentionInput`: The text mentions people, and the mention must be suggested and stored
- `InlineEdit`: A single title or name is renamed where it is shown
- `CodeBlock`: The code is displayed, copied or read, not written
- `FileDropzone`: Images or files accompany the text and must be uploaded
- `Input`: The value is one line in a form, such as a subject or a title

#### `SignaturePad`

[Signature pad](https://docs.tkcode.si/components/signature-pad.md): Smooth ink that thins with speed, with undo, replay, and PNG or SVG export.

Choose instead:

- `Input`: The name is typed and no drawn signature is needed
- `HoldToConfirm`: A press-and-hold decision is the record, with no signature kept
- `Checkbox`: The person accepts terms with a yes or no choice
- `FileDropzone`: A signed file from another service must be attached
- `RichTextEditor`: The content is text the person writes, not a signature

#### `FileDropzone`

[File dropzone](https://docs.tkcode.si/components/file-dropzone.md): A file drop target with the system file picker, paste, and a list that shows each file's upload state.

Choose instead:

- `EmptyState`: An empty page needs a larger call to action with a heading
- `Button`: Only the system picker is needed, with no list of files
- `Select` / `RadioGroup`: The person picks one value from a known set
- `SignaturePad`: A signature is drawn in the app rather than read from disk
- `RichTextEditor`: The content is text and pictures in one document
- `Input` / `Textarea`: The value is a string, not a file

#### `AvatarUpload`

[Avatar upload](https://docs.tkcode.si/components/avatar-upload.md): Drop or pick a photo, move and zoom it under a circle, and watch a ring fill around it while it uploads, with Retry when it fails.

Choose instead:

- `FileDropzone`: Many files, any type, listed with their progress
- `Avatar`: The picture is only shown

### Navigation

#### `Tabs`

[Tabs](https://docs.tkcode.si/components/tabs.md): A tab list that switches between peer views of one object, such as Overview, Activity and Settings, each with its own panel.

Choose instead:

- `SegmentedControl`: The choice is a value, such as a range or a view mode, with no panel of its own
- `Accordion`: Stacked sections are read in order, and several may be open at once
- `Breadcrumb`: The page sits in a hierarchy and the person needs the path back up
- `Pagination`: The views are pages of one collection, not peer views
- `Stepper`: The person completes steps in a fixed order
- `Select`: The list of views is long, and a single choice in a form is enough

#### `Breadcrumb`

[Breadcrumb](https://docs.tkcode.si/components/breadcrumb.md): Show where a page sits in a hierarchy.

Choose instead:

- `Tabs`: The views are peers of the same object, and each has its own panel
- `TreeView`: People browse a hierarchy by expanding and collapsing nodes
- `Pagination`: The results are one collection split into pages
- `Stepper`: The person completes steps in a fixed order
- `PageHeader` (block): A page needs a heading, a breadcrumb and actions in one standard header
- `Select` / `Combobox`: The person picks one value from a list in a form

#### `Pagination`

[Pagination](https://docs.tkcode.si/components/pagination.md): Previous, next and page number buttons for a collection the app loads one page at a time.

Choose instead:

- `Tabs`: The views are peers of one object, and each has its own panel
- `Breadcrumb`: The page sits in a hierarchy and the person needs the path back up
- `Carousel`: The items are viewed one at a time, such as product photos
- `Timeline`: A feed or log is read in order and the list grows as it scrolls
- `ScrollArea`: A long list is read by scrolling, not by changing pages
- `Select` / `NumberField`: The footer also needs a page-size selector or a jump-to-page field
- `DateRangePicker` / `Slider`: The person chooses a range of dates or values, not a page

### Expand

#### `ScrollArea`

[Scroll area](https://docs.tkcode.si/components/scroll-area.md): A native scroll container with thin overlay scrollbars and edge fades that appear only when content overflows.

Choose instead:

- `Carousel`: People move between items one at a time and need a position indicator
- `ExpandableText`: One block of text is long and should show a few lines with Read more
- `ResizablePanels`: The person needs to decide how much room each pane gets
- `Table` / `DataGrid`: The content is rows and columns that people sort or scan
- `TreeView`: Items nest and people move between levels with the keyboard

#### `Accordion`

[Accordion](https://docs.tkcode.si/components/accordion.md): A column of headed rows, such as questions in an FAQ, whose content opens in place one at a time or together.

Choose instead:

- `ExpandableCard`: A single summary card hides details that open in place and can grow sideways
- `ExpandableText`: One paragraph is clamped to a few lines with a "Read more" toggle
- `Tabs`: The reader switches between sibling views of the same content
- `Stepper`: The reader works through ordered steps with a visible position
- `Card`: The content needs no disclosure and should stay visible
- `Table`: The rows are records that people compare or sort

#### `ExpandableCard`

[Expandable card](https://docs.tkcode.si/components/expandable-card.md): A summary card whose header opens a details panel below it, or grows sideways for wide details.

Choose instead:

- `Accordion`: Several sections of text open one at a time as a single list
- `Card`: The card has no details to reveal, so its content stays visible
- `CardStack`: The reader moves between cards rather than opening each one
- `ExpandableText`: One long paragraph should show a few lines with a "Read more" toggle
- `MetricCard`: A single number with its trend is the whole point of the card

#### `ResizablePanels`

[Resizable panels](https://docs.tkcode.si/components/resizable-panels.md): Trade space between panes by dragging the divider between them.

Choose instead:

- `Drawer`: The pane slides over the page and is dismissed before the person returns to it
- `Tabs`: People switch between views and never need two at once, or the window is narrow
- `Accordion`: Sections stack vertically and open one at a time or several at a time
- `ScrollArea`: Content overflows a pane and needs its own scrollbars

#### `ExpandableText`

[Expandable text](https://docs.tkcode.si/components/expandable-text.md): Long text clamped to a few lines with a soft fade that glides open with Read more and closes with Show less, shown only when the text overflows.

Choose instead:

- `Accordion`: Several titled sections open in place, each with its own question
- `ExpandableCard`: A summary card needs a header and a summary line above its hidden details
- `ScrollArea`: The content must keep a fixed height and scroll
- `Textarea`: The reader edits the text rather than reads it
- `TextBlock`: The text is short by design, such as a label or a title

### Overlays

#### `Dialog`

[Dialog](https://docs.tkcode.si/components/dialog.md): A centred modal panel for a decision or a short task that must be finished before the person returns to the page.

Choose instead:

- `Drawer`: The form or the details are too long for one panel, or the page must stay visible
- `BottomSheet`: The task is mobile-first and reads well at a peek height
- `Popover`: The content is small, anchored to one control and does not need a scrim
- `DropdownMenu` / `ContextMenu`: The content is a list of commands rather than a question
- `Alert`: A message stays in the page until it is resolved
- `Toast`: A short result, such as "Project renamed", should disappear on its own

#### `Drawer`

[Drawer](https://docs.tkcode.si/components/drawer.md): A modal panel that slides in from an edge of the window for focused work on the current view, such as filters or one record.

Choose instead:

- `Dialog`: The question is short and must be answered before anything else
- `BottomSheet`: The task is mobile-first and rests at a peek height before it expands
- `Popover`: The content is small, anchored to one control and does not need a scrim
- `Tabs`: Sections of one page switch in place and no panel should cover the page
- `ResizablePanels`: The list and the detail are both permanent parts of the page and the person resizes them
- `ExpandableCard`: A record expands inside the page and the rows around it should move

#### `BottomSheet`

[Bottom sheet](https://docs.tkcode.si/components/bottom-sheet.md): A sheet that rests at a peek or full height and follows your finger.

Choose instead:

- `Dialog`: The person must confirm, cancel or enter a short value before the task continues
- `Drawer`: Filters, settings or record details should sit beside the page on a wide layout
- `Popover`: The content is small, anchored to one control and does not need a scrim
- `Tooltip`: A single line explains an icon button
- `Alert`: A message stays in the page until it is resolved
- `Toast`: A short result, such as "Delivery slot saved", should disappear on its own

#### `Popover`

[Popover](https://docs.tkcode.si/components/popover.md): A small non-modal panel of interactive content anchored to the control that opens it, such as share settings or a filter form.

Choose instead:

- `Tooltip`: A one-line label on hover or focus is enough, and nothing in it is clickable
- `HoverCard`: A read-only preview of a person or link should open on hover, without taking focus
- `Dialog`: The reader must confirm or finish something before they continue
- `DropdownMenu`: The content is a list of commands with arrow-key navigation
- `Drawer`: The content is a longer panel that slides in from an edge of the window

#### `HoverCard`

[Hover card](https://docs.tkcode.si/components/hover-card.md): Preview a person or link on hover or focus without leaving the page.

Choose instead:

- `Tooltip`: A one-line label is enough for an icon, a shortcut or a truncated word
- `Popover`: The content has buttons, inputs or a small form, and a click opens it
- `Avatar` / `AvatarGroup`: You need the portrait or the initials that the card shows, or a group of people
- `Dialog`: The reader must read or act on something before continuing
- `UserMenu`: The menu belongs to the signed-in user's own account
- `DropdownMenu`: A list of commands opens from a trigger

#### `Tooltip`

[Tooltip](https://docs.tkcode.si/components/tooltip.md): A short label shown on hover or keyboard focus for a control that does not explain itself, such as an icon-only button.

Choose instead:

- `Popover`: The content has a link, a button or a form, and a click opens it
- `HoverCard`: A read-only preview of a person or a link is wanted on hover
- `Input`: A message about a field must stay on the page until the field is fixed
- `Dialog`: The reader must read or confirm something before continuing

### Messages

#### `Alert`

[Alert](https://docs.tkcode.si/components/alert.md): An inline notice that stays on the page next to what it concerns until its situation is resolved.

Choose instead:

- `Toast`: A finished action needs a short confirmation that closes by itself
- `ToastStack`: Several results or undo actions arrive from the app and must stack
- `AnnouncementBar`: A site-wide message sits above every page and rotates
- `Dialog`: The person must answer before the page continues
- `Input`: The message belongs to one field, in its description or error row
- `EmptyState`: A list or page has no content to show

#### `Toast`

[Toast](https://docs.tkcode.si/components/toast.md): A short message a page shows for a few seconds after something it started has finished, such as a saved form.

Choose instead:

- `ToastStack`: Several results can be open at once, or the message comes from code outside the page
- `Alert`: The message stays on the page until the person or the data resolves it
- `Dialog`: The person must choose an answer before the page continues
- `AnnouncementBar`: A site-wide notice rotates through messages, or needs a countdown
- `Toast` + `IsOpen`: The page owns one short confirmation and its text, and nothing else needs to queue

#### `ToastStack`

[Toast stack](https://docs.tkcode.si/components/toast-stack.md): An app-wide stack of toasts at the window edge that any control can add a result to, newest in front.

Choose instead:

- `Toast`: The page owns one confirmation and sets its text and open state
- `Alert`: The message stays on the page until the person or the data resolves it
- `AnnouncementBar`: A site-wide notice rotates through several messages
- `Dialog`: The person must answer before the page continues
- `ToastStack` + `Toast.Show`: Results from background work can arrive from any control and may overlap

#### `AnnouncementBar`

[Announcement bar](https://docs.tkcode.si/components/announcement-bar.md): A top banner that rotates messages, counts down, and collapses smoothly when dismissed.

Choose instead:

- `Alert`: The notice belongs to one section or form and stays until it is resolved
- `Toast`: A finished action needs a short confirmation that closes by itself
- `ToastStack`: Results, errors or undo actions from the app must stack at the edge of the window
- `CookieConsent`: The notice asks visitors for a choice about cookies or tracking
- `Countdown`: The countdown is the main content of the page, not a line of a banner
- `Dialog`: The person must answer before the page continues

#### `CookieConsent`

[Cookie consent](https://docs.tkcode.si/components/cookie-consent.md): A consent bar that morphs into preferences and folds into a reopen button.

Choose instead:

- `AnnouncementBar`: The notice is for every visitor and asks for no choice
- `Dialog`: The person must answer before the page continues
- `Toast`: A short confirmation should close by itself
- `Alert`: A plain message belongs to one section of the page
- `Switch`: A single preference is set inside a form in your own page

### Progress

#### `Progress`

[Progress](https://docs.tkcode.si/components/progress.md): A progress bar for a task with a known total, such as an upload or an import, with an optional count and a completion check.

Choose instead:

- `Skeleton`: The content is loading and no progress can be measured
- `UsageMeter`: A value is measured against a limit that people manage
- `Gauge`: One headline metric is shown on a dashboard
- `Stepper`: The task is a sequence of named steps with a current step
- `Countdown`: The remaining time to a fixed moment is the message

#### `Skeleton`

[Skeleton](https://docs.tkcode.si/components/skeleton.md): Placeholder shapes that hold the layout of a block of content, such as an avatar and lines of text, while its data loads.

Choose instead:

- `Progress`: The amount of work is known and can be reported as a share
- `EmptyState`: Loading has finished and there is no content to show
- `TextShimmer`: A short line of text says the system is working
- `Avatar`: The loaded identity is shown in the same place as the placeholder

#### `Stepper`

[Stepper](https://docs.tkcode.si/components/stepper.md): Show where a person is in a multi-step flow and what is done.

Choose instead:

- `Progress`: One value shows how much of a single task is finished
- `Tabs`: Sections are peers and can be opened in any order
- `Timeline`: A list of events over time is the content, such as an order history
- `Skeleton`: The content of a step is loading and has no shape yet
- `Breadcrumb`: The person needs to see the path to a page, not the progress through a flow
- `Select` / `RadioGroup`: The step asks for one value from a list of options

#### `Countdown`

[Countdown](https://docs.tkcode.si/components/countdown.md): A launch countdown with rolling digits that morphs into a live state at zero.

Choose instead:

- `AnnouncementBar`: A site-wide strip needs a countdown, a message and a button
- `Progress`: The share of finished work is known
- `UsageMeter`: A quota or limit is measured against current use
- `Stepper`: The countdown belongs to one step of a flow
- `Alert` / `Toast`: A deadline outcome must be announced to the visitor

#### `UsageMeter`

[Usage meter](https://docs.tkcode.si/components/usage-meter.md): Show what fills an allowance and how close it is to the limit.

Choose instead:

- `Progress`: A task moves toward completion and has no allowance to exceed
- `BarChart`: Categories have no limit and are compared with each other
- `DonutChart`: Only the share of each category in a whole matters, with no limit
- `Gauge`: One value is read against a scale, such as a score or a load
- `MetricCard`: One headline number needs a label, a delta and a trend

#### `OnboardingChecklist`

[Onboarding checklist](https://docs.tkcode.si/components/onboarding-checklist.md): Guide a new workspace through setup, one step at a time.

Choose instead:

- `Stepper`: The steps have a strict order and one current position
- `Progress`: One task runs and its progress is known
- `Accordion`: The sections are content to read, not work to finish
- `Checkbox`: There is one independent choice

### Avatars

#### `Avatar`

[Avatar](https://docs.tkcode.si/components/avatar.md): A compact identity marker for people and accounts.

Choose instead:

- `AvatarGroup`: A short team or set of editors must fit in a header, a card or a table cell
- `UserMenu`: The avatar opens sign out, profile or workspace actions
- `Table`: Names, roles and dates must be read and compared as columns
- `ChatThread` / `CommentThread`: Each message needs its author and time beside the text
- `Badge`: The label is a status or category, not a person
- `Input`: The person's name or email must be typed or edited

#### `AvatarGroup`

[Avatar group](https://docs.tkcode.si/components/avatar-group.md): Show a team or set of contributors in a small space.

Choose instead:

- `Avatar`: One person is shown next to a name, a comment or a record
- `UserMenu`: An avatar opens sign out, profile or workspace actions
- `Table`: Names, roles and other columns must be read and compared
- `MultiSelect`: People are searched and selected from a directory
- `Badge`: The label is a status or category rather than a set of people
- `ChatThread`: The people are the authors of a conversation

#### `Badge`

[Badge](https://docs.tkcode.si/components/badge.md): A small label for status, category, or metadata.

Choose instead:

- `Alert`: A message needs a sentence and stays on the page
- `Toast`: A short confirmation or error should appear and go away on its own
- `ChipGroup`: The user selects or clears values
- `MetricCard`: A large number needs its label, trend and context
- `Avatar`: The status belongs to a person, shown as a dot on the photo
- `Table`: The badges sit in columns that the person sorts and compares

#### `PresenceStack`

[Presence stack](https://docs.tkcode.si/components/presence-stack.md): The people viewing a page right now as overlapping avatars in their own colors; newcomers grow in at the front, leavers shrink away, and the rest fold into a +N chip.

Choose instead:

- `AvatarGroup`: You show the members of a team, not who is here now
- `Avatar`: You show one person
- `LiveVisitors`: You count anonymous visitors on a map

### Cards

#### `Card`

[Card](https://docs.tkcode.si/components/card.md): A tile for one item of a browsable grid, with a visual, title, owner and status, that can grow into a quick look.

Choose instead:

- `MetricCard`: The content is one number with its change and a trend
- `ExpandableCard`: The content opens in place inside the page, without a dialog
- `Dialog`: The view is modal and there is no tile to grow from
- `CardStack`: People decide on one card at a time, with drag, keys and undo
- `Table`: The items are rows that need comparable columns
- `EmptyState`: The grid or list has no items yet

#### `MetricCard`

[Metric card](https://docs.tkcode.si/components/metric-card.md): A dashboard tile with one number, the label that names it, a comparison and an optional change chip.

Choose instead:

- `AnimatedCounter`: The number sits in running text or a heading, without a card
- `Sparkline`: The shape of the series is the message
- `LineChart`: The series needs axes, several lines or a longer history
- `UsageMeter`: The value is a fraction of a limit, such as seats used
- `Card`: The tile holds media, an owner or actions beside the number
- `Countdown`: The number is a time left until a deadline
- `Table`: The values are rows that need sorting and comparison by attribute

#### `EmptyState`

[Empty state](https://docs.tkcode.si/components/empty-state.md): A useful next step when there is nothing to show yet.

Choose instead:

- `Skeleton`: The content is loading and its shape is known
- `Alert`: Something went wrong or needs attention on a page with content
- `Toast`: A result is confirmed and nothing on the page needs replacing
- `Card`: The item is a tile with media, an owner and actions
- `EmptyStates` block: You want a tabbed illustration with several scenes

#### `MetricTicker`

[Metric ticker](https://docs.tkcode.si/components/metric-ticker.md): A strip of live metrics that scrolls like a stock ticker or stays in columns, rolling each value digit by digit and showing how much it moved and in which direction.

Choose instead:

- `AnimatedCounter`: One number rolls on its own
- `Sparkline`: You show how a value moved over time
- `SplitBar`: The numbers are parts of one total
- `LiveVisitors`: You want a full realtime visitors card

### Charts

#### `LineChart`

[Line chart](https://docs.tkcode.si/components/line-chart.md): A multi-series line chart with a gliding crosshair, legend toggles, and paths that morph between ranges.

Choose instead:

- `Sparkline`: The trend sits beside one number, with no axes or legend
- `BarChart`: The categories are discrete days, weeks or months and each value stands alone
- `DonutChart`: The data is a few parts of one whole
- `BrushChart`: The history is long and the reader needs to zoom into a period
- `Streamgraph`: Several layers should read as parts of one stacked total
- `ActivityHeatmap`: The data is a grid of days, such as activity across a year

#### `BarChart`

[Bar chart](https://docs.tkcode.si/components/bar-chart.md): Compare one measure across days and scrub any bar for its value.

Choose instead:

- `LineChart`: The trend over many points, or several series, matters more than single periods
- `Sparkline`: A compact trend sits beside a number in a table or a card
- `ActivityHeatmap`: A full year of daily activity is shown as a grid of squares
- `DonutChart`: The values are parts of one whole that add up to a total
- `AnimatedCounter`: A single changing number is the whole message, without a chart

#### `DonutChart`

[Donut chart](https://docs.tkcode.si/components/donut-chart.md): A donut chart of how a whole divides into two to six parts, with a legend and the total or the pointed part in the center.

Choose instead:

- `BarChart`: There are more than six parts, or the reader must rank them
- `WaffleChart`: The share is best read as a count of cells
- `Treemap`: The parts nest inside groups and need drill-down
- `Gauge`: One value is read against a range and thresholds
- `UsageMeter`: A quota or a limit is the point of the panel
- `LineChart`: The question is how the split changes over time

#### `Streamgraph`

[Streamgraph](https://docs.tkcode.si/components/streamgraph.md): Layered streams on a wiggle baseline that morph between ranges, with a layer you can isolate and read week by week.

Choose instead:

- `LineChart`: The reader must compare exact values, or the data has negative values
- `BarChart`: There are a few discrete periods or categories to compare
- `Ridgeline`: You compare the distributions of several groups, not their totals over time
- `DonutChart`: You show the share of each part of one total at a single moment
- `Sparkline`: You show the trend of a single total beside its headline value

#### `BrushChart`

[Brush chart](https://docs.tkcode.si/components/brush-chart.md): A dense time series with an overview strip: drag a window to zoom, resize it by its handles, and read events in place.

Choose instead:

- `LineChart`: The period is short, several series must be compared or values can be negative
- `Sparkline`: The trend sits in a table cell or a KPI tile and needs no interaction
- `Streamgraph`: The question is how the parts of a whole change over time
- `AnimatedCounter`: One total changes and the number itself is the point
- `BarChart`: Values are compared by period rather than read along a continuous timeline

#### `WaffleChart`

[Waffle chart](https://docs.tkcode.si/components/waffle-chart.md): A ten by ten unit chart where every cell is one percent, and cells fly to their new group when the data changes.

Choose instead:

- `DonutChart`: One share with a total in the center, in a narrow space
- `BarChart`: Readers must compare the size of categories exactly
- `LineChart` / `Streamgraph`: The shares change over time
- `Treemap`: Categories are nested and need drill-down
- `Progress` / `UsageMeter`: One task's completion, or one quota against its limit

#### `SlopeChart`

[Slope chart](https://docs.tkcode.si/components/slope-chart.md): Before and after on two axes: lines draw in, rank moves sit beside each value, and switching datasets slides every line to its new slope.

Choose instead:

- `LineChart`: There are three or more moments, and the time axis matters
- `BarChart`: Each item has one value at a single moment, or the list is longer than about ten
- `Ridgeline`: Each group is a distribution of many observations, not one value
- `DonutChart`: The data is parts of one whole, not a change between two moments
- `Sparkline`: A compact trend sits beside a single number

#### `Sparkline`

[Sparkline](https://docs.tkcode.si/components/sparkline.md): Show a compact trend beside a value.

Choose instead:

- `BarChart`: Each period is a separate value and people compare the periods
- `LineChart`: The trend needs a value axis, a time axis, several series or a legend
- `MetricCard`: There is one current value, and its change matters more than its path
- `Gauge`: The value is read against a fixed range or a threshold, such as a quota
- `BrushChart`: A long series needs a zoomable window over the full range
- `Treemap`: The question is how a total splits among parts, not how it moved over time

#### `Gauge`

[Gauge](https://docs.tkcode.si/components/gauge.md): A 270 degree ring that shows where a reading sits in a known range, with the percentage in the center and named bands.

Choose instead:

- `Progress`: A task is running or finishing and the reader waits for it
- `UsageMeter`: A plan or quota is consumed over a billing period
- `DonutChart`: Several parts make up one total
- `Sparkline` / `LineChart`: The value's movement over time is the point
- `MetricCard`: One number needs its change and a trend next to it

#### `ActivityHeatmap`

[Activity heatmap](https://docs.tkcode.si/components/activity-heatmap.md): See a year of activity at a glance, one square per day.

Choose instead:

- `BarChart`: The reader compares exact values across days, weeks or categories
- `Calendar`: A person picks a date for input, such as a booking or a due date
- `LineChart`: A continuous value over time matters more than the rhythm of single days
- `Sparkline`: A small trend sits beside a number in a table row or a KPI card
- `DatePicker`: A form field needs a single date, not a view of activity

#### `AnimatedCounter`

[Animated counter](https://docs.tkcode.si/components/animated-counter.md): A large number whose changed digits roll to the new value, like an odometer, without changing its width.

Choose instead:

- `MetricCard`: The number needs a card, a title and a change indicator
- `Sparkline`: The number needs a compact trend next to it
- `TextMorph`: The changing content is a word or a phrase, not a number
- `NumberField` / `MoneyInput`: The person types or edits the number
- `Table`: Many numbers are shown in rows that people scan and sort

#### `Ridgeline`

[Ridgeline](https://docs.tkcode.si/components/ridgeline.md): Overlapping distributions, one ridge per group: hover to lift a ridge and read its quartiles, switch datasets and every curve morphs.

Choose instead:

- `BarChart`: Each group has one summary value to compare exactly
- `LineChart`: The x axis is time and the reader follows a value over it
- `Streamgraph`: Several layers should be read as parts of a stacked total over time
- `BrushChart`: One dense time series needs zooming and a range selection
- `DonutChart`: The data is a few parts of one whole
- `ActivityHeatmap`: The data is a grid of counts per day or per hour

#### `Treemap`

[Treemap](https://docs.tkcode.si/components/treemap.md): A squarified treemap: click to drill and the tiles grow to fill the view, with a breadcrumb back and metrics that morph every tile.

Choose instead:

- `BarChart`: Values are close to each other and the reader must compare them exactly
- `DonutChart`: There are a few parts of one whole and the share is the message
- `LineChart`: The question is how a total changed over time
- `Streamgraph`: The mix of parts changes over time and the flow is the story
- `Breadcrumb`: A navigation path is needed on a page that has no treemap
- `DataGrid`: The reader needs every node with its exact values, sorted and filtered

#### `SplitBar`

[Split bar](https://docs.tkcode.si/components/split-bar.md): One bar split into parts by their share of a total, with a legend of labels, values and percentages; the parts spring to their new shares as the data changes.

Choose instead:

- `BarChart`: You compare several totals or a series over time
- `Progress`: You show how far one task has come
- `MetricTicker`: You show several live numbers rather than parts of one total

### Advanced charts

Package: `TKCode.Arc.AdvancedCharts`, `UseArcAdvancedCharts()`.

#### `DataGrid`

[Data grid](https://docs.tkcode.si/components/data-grid.md): A spreadsheet grid with range selection, inline editing, a fill handle, clipboard, undo, sorting, filters, grouping, totals and export.

Choose instead:

- `Table`: The records are read-only, and people sort, select and page through them
- `Input` / `Select` / `DatePicker`: People edit one record at a time, with validation per field
- `Card` / `ReorderableList`: Each item has its own content, images or actions
- `TreeView`: The data is hierarchical and people expand branches
- `BarChart` / `MetricCard`: The point is a figure or a trend, not the individual rows

#### `Sunburst`

[Sunburst](https://docs.tkcode.si/components/sunburst.md): A hierarchy drawn as concentric rings: click a segment to make it the new centre, with a breadcrumb back, a rolling total and a legend of shares.

Choose instead:

- `Treemap`: The tree has many small leaves and area reads better than angle
- `DonutChart`: There is one level, and the share is the message
- `BarChart`: Values are close and must be compared exactly
- `TreeView`: The reader browses the tree item by item
- `DataGrid`: The reader needs every node with its exact value

#### `SankeyFlow`

[Sankey flow](https://docs.tkcode.si/components/sankey-flow.md): Flows between stages drawn as ribbons with drifting particles: hover or focus a node or ribbon to trace its share through the whole journey.

Choose instead:

- `BarChart`: Each step has one value to compare exactly
- `DonutChart`: The data is a few parts of one whole
- `Treemap`: The parts nest in a hierarchy
- `Streamgraph`: The layers change over time
- `WorkflowCanvas`: The shape of the process matters, not a quantity

#### `FunnelChart`

[Funnel chart](https://docs.tkcode.si/components/funnel-chart.md): A tapered conversion funnel with the drop-off at each step: split or isolate segments on a spring, and watch dots leave the band at the real rates.

Choose instead:

- `BarChart` for groups without an order.
- `DonutChart` for a share of a whole.
- `LineChart` for a conversion rate over time.
- `Treemap` for a breakdown by size.
- `DataGrid` for the exact numbers behind the funnel.

#### `RadarChart`

[Radar chart](https://docs.tkcode.si/components/radar-chart.md): Compare several profiles on one web of measures: swap a profile and its shape morphs, sweep the axes and each value reads out.

Choose instead:

- `BarChart`: Values on one measure should be ranked exactly
- `LineChart`: The x axis is time
- `SlopeChart`: Two moments should be compared across several items
- `DonutChart`: The values are parts of one whole
- `Gauge`: One value against its range is the whole story

#### `RealtimeStream`

[Realtime stream](https://docs.tkcode.si/components/realtime-stream.md): A live line chart that scrolls as readings arrive, holds still under the pointer so a point can be read, and marks readings flagged as anomalies.

Choose instead:

- `LineChart`: The data is complete and several series are compared
- `BrushChart`: One long series needs zooming and a range selection
- `Sparkline`: The trend is a small detail next to other content
- `Gauge`: Only the current value against its limits matters
- `AnimatedCounter`: Only the current number matters and it has no limits

#### `RaceBarChart`

[Race bar chart](https://docs.tkcode.si/components/race-bar-chart.md): A ranking that changes over time: bars slide past each other as their values climb, and a timeline plays, pauses or scrubs the periods.

Choose instead:

- `BarChart`: There is one period to compare
- `LineChart`: Every period should stay visible at once
- `Streamgraph`: The total matters along with its parts
- `DataGrid`: People need to look up exact values

#### `WindRoseChart`

[Wind rose chart](https://docs.tkcode.si/components/wind-rose-chart.md): Show how often the wind blows from each direction and how hard: petals stacked by speed on a percent or count axis, with the calm share in the centre.

Choose instead:

- `RadarChart`: Each direction or measure has one value
- `BarChart`: Directions should be compared exactly, or there is no circular order
- `Sunburst`: Shares are nested in a hierarchy rather than spread around a circle
- `LineChart`: Wind speed or direction over time
- `ActivityHeatmap`: Two cyclic dimensions, such as hour of day by weekday

### Workflow

Package: `TKCode.Arc.Workflow`, `UseArcWorkflow()`.

#### `WorkflowCanvas`

[Workflow canvas](https://docs.tkcode.si/components/workflow-canvas.md): Show a workflow on a dotted canvas and play its runs: each step lights up in turn, the data draws along the edges, and every step reports its result and time.

Choose instead:

- `Stepper`: a straight sequence of steps a person works through.
- `AgentPlan`: an agent's plan as an editable checklist.
- `AgentTimeline`: a replay of a multi-agent run on one time axis.
- `DataFlow`: an illustration of data moving from sources to destinations.

### Dock

Package: `TKCode.Arc.Dock`, `UseArcDock()`.

#### `DockLayout`

[Dock layout](https://docs.tkcode.si/components/dock-layout.md): An IDE-style layout of tabbed panes in nested, resizable splits around a document area: drag panes to dock them, float them in their own windows, auto-hide tools to the edges, bind documents to a collection, switch panes from the keyboard, and save layouts to JSON.

Choose instead:

- `ResizablePanels`: a fixed row or column of resizable panes.
- `Tabs`: switch between views at one level.
- `ArcWindow`: a desktop window with an Arc title bar.

### Video

Package: `TKCode.Arc.Video`, `UseArcVideo()`.

#### `VideoPlayer`

[Video player](https://docs.tkcode.si/components/video-player.md): Play a video with controls over the picture: seek with chapters, volume, speed, captions and full screen, drawn in Arc's style and decoded by the platform's own player.

Choose instead:

- `VideoSurface`: the picture alone, for backgrounds and controls of your own.
- Media player block: an audio player with a playlist.
- `Carousel`: browse a set of pictures.

#### `VideoSurface`

[Video surface](https://docs.tkcode.si/components/video-surface.md): Show a video's picture with nothing over it, as a background or under controls of your own; it clips, fades and transforms like any control.

Choose instead:

- `VideoPlayer`: the picture with controls, captions and keyboard support.
- `Image`: a still picture.

### PDF

Package: `TKCode.Arc.Pdf`, `UseArcPdf()`.

#### `PdfViewer`

[PDF viewer](https://docs.tkcode.si/components/pdf-viewer.md): View a PDF with thumbnails, a table of contents, search, text selection, links and password prompts, rendered by PDFium on desktop and pdf.js in a browser.

Choose instead:

- `PageViewer`: The pages are pictures, or your code renders them
- `Markdown`: The text should reflow to the width
- `ArcImage`: A single picture sits in a layout

### Tables

#### `Table`

[Table](https://docs.tkcode.si/components/table.md): Compare structured records with sortable columns.

Choose instead:

- `ReorderableList`: The person orders the items by dragging them, and no column describes the order
- `Timeline`: The records are events in time order and the sequence matters more than the fields
- `FilterToolbar`: The rows need filters or search fields above them before they are compared
- `Pagination`: The result set is too large to load at once, and each page is a separate query
- `TreeView`: The records nest, and people open and close each level
- `CodeBlock`: The value is a snippet to read and copy, not a set of comparable records

#### `TreeTable`

[Tree table](https://docs.tkcode.si/components/tree-table.md): A table with nested rows, tri-state selection, hierarchy-preserving sort, and lazy-loaded children.

Choose instead:

- `TreeView`: The hierarchy is navigation with one label per node
- `Table`: The records are flat and compared by column
- `DataGrid`: People edit cells and select ranges
- `Accordion`: A few sections open into free-form content

#### `TreeView`

[Tree view](https://docs.tkcode.si/components/tree-view.md): Navigate nested folders and structured content.

Choose instead:

- `Accordion`: A few sections of prose open and close, and the order is fixed
- `Breadcrumb`: The page shows its place in a hierarchy and links back up it
- `JsonViewer`: The nested data is one document that people inspect and copy
- `CodeBlock`: The selected file's source is shown beside the tree
- `Table`: The records share fields that people compare by column
- `ReorderableList`: The person orders a flat list by dragging

#### `ReorderableList`

[Reorderable list](https://docs.tkcode.si/components/reorderable-list.md): Organize items with direct drag and drop.

Choose instead:

- `Table`: The order comes from the values in a column, and people sort by it
- `SwipeActions`: A row needs quick actions such as archive or snooze, not a new place
- `TreeView`: The items nest, and people expand folders or categories to find them
- `ChipGroup`: People pick from a fixed set of options and the order is not theirs to set

#### `FilterToolbar`

[Filter toolbar](https://docs.tkcode.si/components/filter-toolbar.md): The strip above a table or list with the applied filters as removable chips, an Add filter menu, search and a reset.

Choose instead:

- `ChipGroup`: The options are a short fixed set that people switch between, and all are visible
- `SearchField`: The page searches text and has no facets to narrow
- `Table`: The rows the filters leave are shown and sorted in a table
- `MultiSelect`: A form stores several values on a record
- `Combobox`: One value must be chosen from a long list that needs its own search

#### `CodeBlock`

[Code block](https://docs.tkcode.si/components/code-block.md): A read-only code viewer with a file-name header, syntax colors and a copy button.

Choose instead:

- `CopyButton`: The thing to copy is one value, not a file or a snippet
- `JsonViewer`: People search, expand or copy parts of a JSON document
- `TreeView`: The files form a hierarchy, and the code shown depends on the selection
- `Markdown`: Code sits inside prose, such as a help article or a changelog
- `Textarea`: The text is plain and people must edit it

#### `JsonViewer`

[JSON viewer](https://docs.tkcode.si/components/json-viewer.md): A collapsible JSON tree with search, paging for long arrays, and copy value or path.

Choose instead:

- `CodeBlock`: The JSON is a snippet people copy as text, such as a sample request
- `TreeView`: The nested items are folders, files or categories that people select
- `Table`: The records share one shape and people compare them by column
- `CopyButton`: A single value, such as an ID or a key, needs a copy action beside it

### Activity

#### `Timeline`

[Timeline](https://docs.tkcode.si/components/timeline.md): Follow what happened, newest first, grouped by day.

Choose instead:

- `CommentThread`: Replies hang off one object and can be resolved
- `ChatThread`: People talk in turns, with typing and read receipts
- `Table`: The reader sorts or compares the records
- `Stepper`: The steps are fixed and one of them is current
- `Alert`: A single current status belongs next to one item

#### `CommentThread`

[Comment thread](https://docs.tkcode.si/components/comment-thread.md): Threaded comments with replies, reactions, mentions, inline edit, and resolve.

Choose instead:

- `ChatThread`: People talk in turns, with typing and read receipts
- `Timeline`: The history is a list of events across many objects
- `MentionInput`: You need one input with mentions, not a discussion
- `Textarea`: A single note is written, and nobody replies to it
- `Avatar`: You need the portrait or initials of a person outside the thread

#### `ChatThread`

[Chat thread](https://docs.tkcode.si/components/chat-thread.md): A chat thread with grouped messages, reactions, read receipts, typing, and a composer with attachments.

Choose instead:

- `ChatComposer`: You need the text box and attachment tray without the message list
- `CommentThread`: Replies nest under one object, such as a review comment, and can be resolved
- `Timeline`: The history is a list of events across many objects, not a conversation
- `Textarea`: A note or description is written in several lines, with no replies
- `MentionInput`: A field completes @mentions while people type a single message

### Media

#### `ImageCompare`

[Image compare](https://docs.tkcode.si/components/image-compare.md): Drag a divider across two images to see what changed.

Choose instead:

- `Carousel`: The reader flips through several pictures or slides
- `CardStack`: Each picture needs a keep or pass decision
- `Tabs`: Three or more versions of one picture are switched between
- `ResizablePanels`: Two panes of live app content are resized against each other
- `Slider`: A value is chosen on a track, with no picture
- `Table`: Two sets of numbers or records are compared

#### `Carousel`

[Carousel](https://docs.tkcode.si/components/carousel.md): Browse a row of slides by dragging, flicking, or arrowing through them.

Choose instead:

- `CardStack`: Each item in the row needs a keep or pass decision
- `ImageCompare`: Two versions of one picture are compared with a draggable divider
- `Tabs`: The row switches between sections with different content
- `Accordion` / `ExpandableText`: The reader must read the content in full, in order
- `Alert` / `AnnouncementBar`: A message must stay visible until the user reads it
- `Table`: The reader scans, sorts or compares many records

#### `CardStack`

[Card stack](https://docs.tkcode.si/components/card-stack.md): Review a deck one card at a time, with a throw and an undo.

Choose instead:

- `Table`: The reader compares many records by column or sorts them
- `Carousel`: People browse slides, banners or photos without a decision
- `SwipeActions`: Each row of a list needs a quick action such as archive or snooze
- `ReorderableList`: The person changes the order of a list they own
- `Checkbox` / `Switch`: A single yes or no sits inline in a form
- `Stepper`: The task is a fixed sequence of steps rather than a queue of items

#### `PageViewer`

[Page viewer](https://docs.tkcode.si/components/page-viewer.md): Zoom, pan and page through pictures or pages rendered on demand.

Choose instead:

- `PdfViewer`: The document is a PDF file
- `Carousel`: The reader flips through slides by dragging
- `ImageCompare`: Two versions of one picture are compared
- `ArcImage`: A single picture sits in a layout
- `Markdown`: The text should reflow to the width

### Text effects

Decorative: effects and showpieces. Use one only when the brief asks for that effect, not for ordinary controls.

#### `TextReveal`

[Text reveal](https://docs.tkcode.si/components/text-reveal.md): A headline or short paragraph whose words rise in once when it appears on screen.

Choose instead:

- `InViewTitle`: A section title reveals as the reader scrolls to it
- `TextShimmer`: A status line shows work that is still running
- `TextMorph`: A short label changes state and the letters should move to the new text
- `Alert`: A warning or a message must be read at once
- `Card`: The headline sits on a card that holds its own content

#### `InViewTitle`

[In-view title](https://docs.tkcode.si/components/in-view-title.md): Bring a section title in as it scrolls into view.

Choose instead:

- `TextReveal`: The headline is the first thing on the page and should play when it appears
- `TextShimmer`: A status line shows work that is still running
- `TextMorph`: A short label changes state and the letters should move from the old text to the new
- `Accordion`: A heading opens and closes the content beneath it
- `Alert`: A warning or a message must be read at once, without a reveal

#### `TextMorph`

[Text morph](https://docs.tkcode.si/components/text-morph.md): Morph a label into its next state, letter by letter.

Choose instead:

- `Button`: The label belongs to a control that is clicked
- `CopyButton`: The label confirms that something was copied
- `TextShimmer`: A status line shows work that is still running
- `TextReveal`: A headline should play once when it appears
- `AnimatedCounter`: A figure counts up or down over time
- `Toast`: A full sentence must be read, such as the result of an action

#### `TextShimmer`

[Text shimmer](https://docs.tkcode.si/components/text-shimmer.md): Show ongoing work with a calm light across the words.

Choose instead:

- `Skeleton`: Content is loading and the page needs placeholder shapes that match the final layout
- `Progress`: The amount of work done is known and can be shown as a bar or a value
- `Stepper`: The job has fixed, named steps and people need to see where they are in them
- `TextMorph`: A short label changes state and the letters should morph into the next label
- `Alert`: A failure, an expired session or a result needs the person's attention and a next step
- `TextReveal`: A heading or a short paragraph enters the page for the first time

#### `SlotText`

[Slot text](https://docs.tkcode.si/components/slot-text.md): Text and numbers that spin into their new value like slot machine reels.

Choose instead:

- `AnimatedCounter`: A number updates often and should settle quickly
- `TextMorph`: A short label changes letter by letter
- `TextReveal`: A piece of text appears for the first time
- `TextShimmer`: Text shows that work is in progress

### Layout

#### `WaterfallPanel`

[Waterfall panel](https://docs.tkcode.si/components/waterfall-panel.md): A masonry panel: cards of different heights flow into equal columns, each to the shortest one, so they pack without gaps.

Choose instead:

- `TilePanel`: a grid of tiles that span rows and columns.
- `CyclicPanel`: a list that loops without end.

#### `TilePanel`

[Tile panel](https://docs.tkcode.si/components/tile-panel.md): A start-screen tile grid: tiles span rows and columns, take the first free place without overlapping, and resize with the panel.

Choose instead:

- `WaterfallPanel`: equal columns of children with free heights.
- `CyclicPanel`: a list that loops without end.

#### `CyclicPanel`

[Cyclic panel](https://docs.tkcode.si/components/cyclic-panel.md): A list that loops without a seam: after the last item comes the first, scrolled by wheel, touchpad or code, with the visible items reported.

Choose instead:

- `Carousel`: paged slides with dots, arrows and autoplay.
- `WaterfallPanel`: equal columns of children with free heights.
- `TilePanel`: a grid of tiles that span rows and columns.

#### `Sticky`

[Sticky](https://docs.tkcode.si/components/sticky.md): Keep any element of a scrolling page at the top once it scrolls there, like CSS sticky: toolbars stay in view and group headers push each other away.

Choose instead:

- `ScrollArea`: a scrolling region in Arc's style.
- `TocProgress`: a table of contents that follows the reader down a page.

#### `BackToTop`

[Back to top](https://docs.tkcode.si/components/back-to-top.md): A round button that appears once a long list, log or feed has scrolled past a threshold and smoothly scrolls it back to the top.

Choose instead:

- `ScrollArea`: the scroll container with overlay scroll bars and edge fades, which works as a target.
- `CyclicPanel`: a list that loops without end and so has no top to go back to.

### Extras

#### `Markdown`

[Markdown](https://docs.tkcode.si/components/markdown.md): Render Markdown documents and streamed replies in Arc's style, with fenced code highlighted in Arc's syntax palette.

Choose instead:

- `CodeBlock`: One code sample with its own copy action
- `Textarea`: The person edits multi-line text, and the raw source is what matters
- `Table`: The records must be sorted, such as a table of invoices

#### `TokenTextEditor`

[Token text editor](https://docs.tkcode.si/components/token-text-editor.md): A multi-line text editor whose tokens, such as commands and mentions, behave as single units, with triggers that open a query for your own list.

Choose instead:

- `MentionInput`: You need people and channels with suggestions out of the box
- `Textarea`: The text has no tokens
- `TagInput`: The value is a list of tags
- `AiComposer`: You need a full prompt box: attachments, tools, model and send

#### `Cascader`

[Cascader](https://docs.tkcode.si/components/cascader.md): Pick one node of a hierarchy level by level, such as province, city and district, with a field and menu that match Select.

Choose instead:

- `Select`: a single level of options.
- `Combobox`: a single level that you search by typing.
- `TreeView`: a whole tree on the page.

#### `TreeSelect`

[Tree select](https://docs.tkcode.si/components/tree-select.md): Pick one node or check several in a dropdown tree, with a search that keeps the path to every match and parents that check their whole branch.

Choose instead:

- `Cascader`: one node, level by level.
- `MultiSelect`: several values from a flat list.
- `TreeView`: a tree on the page.

#### `TransferBox`

[Transfer box](https://docs.tkcode.si/components/transfer-box.md): Move items between two lists, one by one, as a selection or all at once, with select all, search and the bound collections edited in place.

Choose instead:

- `MultiSelect`: The chosen values must fit in a compact field
- `ChipGroup`: A few options that fit on one or two lines
- `Checkbox`: Each option is a yes or no answer in a form
- `ReorderableList`: People arrange the chosen items in order
- `TreeView`: The items form a hierarchy

#### `PropertyGrid`

[Property grid](https://docs.tkcode.si/components/property-grid.md): Edit the properties of one or more objects in rows of label and editor, grouped by category, with search, nested values and lists.

Choose instead:

- `Input`, `NumberField`, `Switch`, `Select`, `ColorPicker` and `DatePicker`: the built-in editors.
- `TreeTable` and `TreeView`: show a hierarchy of records rather than the properties of one.
- `Accordion`: groups content under headers that open and close, like the grid's categories.

#### `ArcWindow`

[Window](https://docs.tkcode.si/components/arc-window.md): A desktop window with an Arc title bar: left, center and right areas for your controls, native dragging, snapping and resizing, and caption buttons that follow the theme.

Choose instead:

- `Dialog`, `Drawer` and `BottomSheet`: content that opens over the window.
- `WindowCaptionButtons`: minimize, maximize and close for a window whose content reaches the top.
- `DropdownMenu`: menus for the bar's left area.
- `Tabs`: tabs for the bar's center area.

#### `WindowCaptionButtons`

[Window caption buttons](https://docs.tkcode.si/components/window-caption-buttons.md): Minimize, maximize and close for a window whose content reaches the top: put them in your own header, and they follow the window and open Snap Layouts on Windows.

Choose instead:

- `ArcWindow`: The window keeps the Arc title bar, which draws the same buttons beside your controls
- `PageHeader`: A page header with breadcrumbs, a title and actions is also the window's title bar
- `Dialog`: A task interrupts the page; inside an `ArcOverlayHost` it leaves the title bar uncovered
- `Button`: A panel or a card needs its own close button

#### `NumberFilterBox`

[Number filter box](https://docs.tkcode.si/components/number-filter-box.md): One number filter condition: a checkbox to switch it on, an operator shown as a symbol and a value, with an optional tolerance.

Choose instead:

- `TextFilterBox`: the same row for text, with contains, starts with, ends with, equals and regular expressions.
- `FilterToolbar`: chips for a handful of quick facets above a list.
- `NumberField`: a number in a form, without an operator.

#### `TextFilterBox`

[Text filter box](https://docs.tkcode.si/components/text-filter-box.md): One text filter condition: a checkbox to switch it on, contains, starts with, ends with, equals or a regular expression, and case sensitivity.

Choose instead:

- `NumberFilterBox`: the same row for numbers, with = ≠ < ≤ > ≥ and a tolerance.
- `SearchField`: one search box for a whole list.
- `FilterToolbar`: chips for a handful of quick facets above a list.

#### `EnumSelector`

[Enum selector](https://docs.tkcode.si/components/enum-selector.md): Pick from the members of an enum: radio options for a plain enum, and checkboxes that combine flags for a [Flags] enum, described at compile time without reflection.

Choose instead:

- `RadioGroup`: one choice from options you list yourself.
- `Checkbox`: a single binary choice.
- `ChipGroup`: filters picked as chips.
- `Select`: a long list of choices in a menu.
- `PropertyGrid`: edits enum properties along with the rest of an object, also from compile-time descriptions.

#### `FluidTabControl`

[Fluid tab control](https://docs.tkcode.si/components/fluid-tab-control.md): Tabs beside one scroll area that holds every tab's content in order. Picking a tab scrolls to its section, and scrolling selects the tab of the section in view.

Choose instead:

- `Tabs`: Each view replaces the others, and reading them together makes no sense
- `Accordion`: The person opens one or a few sections at a time
- `Stepper`: Sections must be completed in order
- `ScrollArea`: You need the scroll area alone, without a tab list

#### `Form`

[Form](https://docs.tkcode.si/components/form.md): A light form scope: labelled items with required marks and help text that show the view model's validation errors when you choose, and a submit that scrolls to the first invalid field.

Choose instead:

- `Field`: the label, description and error structure of one editor.
- `Input`, `PasswordField`, `Select`, `Checkbox`: the fields that go inside items.
- `PropertyGrid`: edit an object's properties without writing a form.
- `MultiStepForm`: a form split into steps.

#### `RadialMenu`

[Radial menu](https://docs.tkcode.si/components/radial-menu.md): Commands in a ring around the pointer: right-click or hold to open it, then click an item, or hold, flick toward it and let go.

Choose instead:

- `ContextMenu`: More than eight actions, groups or shortcut hints
- `DropdownMenu`: The actions need a visible trigger
- `SegmentedControl`: The choice is a value that stays visible
- `CommandPalette`: People search for commands by name

#### `OnScreenKeyboard`

[On-screen keyboard](https://docs.tkcode.si/components/on-screen-keyboard.md): A touch keyboard for kiosks and panels without a physical one: QWERTY, a number pad, a PIN pad or a layout of your own, typing into the focused field without taking its focus.

Choose instead:

- `NumberField`: A bounded number set with steps, a wheel or scrubbing
- `Slider`: An approximate value on a range
- `Select`: One option from a known list
- `OtpInput`: A one-time code in separate boxes
- `ShortcutRecorder`: A key combination from a physical keyboard

### Loaders

Package: `TKCode.Arc.Special`, `UseArcSpecial()`.

#### `StretchRefresh`

[Stretch refresh](https://docs.tkcode.si/components/stretch-refresh.md): A feed you pull down to refresh: the rows spread apart, a line stretches across the gap until it is time to let go, then runs while new items arrive.

Choose instead:

- `PullToRefresh`: A phone screen's own scrolling content should refresh by pull
- `Timeline`: The events are a fixed history
- `Pagination`: Older entries come in pages

#### `MorphLoader`

[Morph loader](https://docs.tkcode.si/components/morph-loader.md): A tiny loader whose four strokes morph between dots, bars, a ring and a square, then fold into a check or a cross when the work finishes.

Choose instead:

- `Progress`: You know how much of the work is done
- `Skeleton`: Content is about to fill a layout
- `SkeletonMorph`: Placeholders should grow into the content

#### `SkeletonMorph`

[Skeleton morph](https://docs.tkcode.si/components/skeleton-morph.md): Loading placeholders that stretch into the real content block by block, while the card eases to its new height.

Choose instead:

- `Skeleton`: You need a placeholder, or long virtualized lists
- `MorphLoader`: A compact indicator is enough
- `Progress`: Loading takes long enough to show how far it is

#### `BlackHole`

[Black hole](https://docs.tkcode.si/components/black-hole.md): A delete transition that spirals the chosen items into a small singularity while the rest of the list bends around it, and spins them back out on undo.

Choose instead:

- `SkeletonMorph` for content that grows out of its placeholders.
- `StretchRefresh` for a pull-to-refresh feed.
- `Toast` for the result message and its Undo.

#### `ChargeSession`

[Charge session](https://docs.tkcode.si/components/charge-session.md): A live charging card: energy flows from the charger along the cable into the battery, which fills toward a draggable limit while power, energy, time and cost update.

Choose instead:

- `Progress`: A single percentage, nothing to drag

### Playful

Package: `TKCode.Arc.Special`, `UseArcSpecial()`.

Decorative: effects and showpieces. Use one only when the brief asks for that effect, not for ordinary controls.

#### `StickerPeel`

[Sticker peel](https://docs.tkcode.si/components/sticker-peel.md): A surface of stickers with a real peel. Hovering lifts a corner, pulling folds the sticker back with its paper backing showing, and letting go sticks it down where you dropped it.

Choose instead:

- `ReorderableList`: The order of the items matters
- `GravityWell`: A grid of pictures should react to the pointer

#### `PageCurl`

[Page curl](https://docs.tkcode.si/components/page-curl.md): A small book that opens on its cover, with pages that fold along a line that follows the pointer.

Choose instead:

- `Carousel`: You have a row of slides of any length
- `CardStack`: Items are a deck rather than a sequence

#### `OrbitLogos`

[Orbit logos](https://docs.tkcode.si/components/orbit-logos.md): An integrations orbit: your product mark in the centre, logos on two slowly turning rings, and a card that morphs out of the logo you pick.

Choose instead:

- `HoverCard` previews a person or link on hover without leaving the page.
- `Carousel` browses a row of slides instead of a ring of logos.

#### `TicketTear`

[Ticket tear](https://docs.tkcode.si/components/ticket-tear.md): An event ticket with a stub you tear off. It rips along the perforation one hole at a time, following your hand, and once free it falls away.

Choose instead:

- `HoldToConfirm`: An action is risky and needs a plain label
- `StickerPeel`: People arrange marks for fun, and nothing is used up

#### `SandText`

[Sand text](https://docs.tkcode.si/components/sand-text.md): A line of text that crumbles into grains of sand and drifts off on the wind, then gathers back grain by grain into the same letters.

Choose instead:

- `TextMorph`: A label changes to a new label
- `TextReveal`: A headline should arrive, not leave

#### `TypewriterTerminal`

[Typewriter terminal](https://docs.tkcode.si/components/typewriter-terminal.md): A terminal window that plays a script, typing each command at a person's pace and printing the output line by line, with a caret that blinks while it waits.

Choose instead:

- `CodeBlock`: People need to read or copy code
- `InstallSnippet`: A quick start needs steps people follow and copy

#### `PrizeWheel`

[Prize wheel](https://docs.tkcode.si/components/prize-wheel.md): A prize wheel with weighted slices. A spin draws the winner by its odds and slows to a stop on it while the pegs flick the pointer.

Choose instead:

- `TicketTear`: A reward is redeemed with a gesture
- `AnimatedCounter`: A number should count to its value

### Data

Package: `TKCode.Arc.Special`, `UseArcSpecial()`.

#### `BookingPill`

[Booking pill](https://docs.tkcode.si/components/booking-pill.md): A compact booking bar for place, dates and guests. Each segment opens its own picker, and the pill widens around the open one while a raised chip glides under it.

Choose instead:

- `DateRangePicker`: Only a range of dates
- `SearchField`: A single text search

#### `ActivityRings`

[Activity rings](https://docs.tkcode.si/components/activity-rings.md): Concentric rings for daily goals. Each ring fills on a spring, closes at its goal and keeps going round past it, with a legend whose numbers roll.

Choose instead:

- `Gauge`: One value on a scale
- `UsageMeter`: One quota with a hard limit

#### `TimeDial`

[Time dial](https://docs.tkcode.si/components/time-dial.md): A round dial for picking a time of day or a length of time. Drag the handle around the face; it snaps to steps and answers the arrow keys.

Choose instead:

- `TimePicker`: People type or pick an exact time
- `Slider`: A plain number on a line

#### `DateReel`

[Date reel](https://docs.tkcode.si/components/date-reel.md): A date picker made of turning wheels for day, month and year. Flick a wheel and it coasts, then comes to rest on a row.

Choose instead:

- `DatePicker`: Dates near today, where the week matters
- `DateRangePicker`: A stay or a period with a start and an end

### Widgets

Package: `TKCode.Arc.Special`, `UseArcSpecial()`.

#### `KeycapKeyboard`

[Keycap keyboard](https://docs.tkcode.si/components/keycap-keyboard.md): A keyboard of keycaps that lights up a shortcut, shows what keys do while modifiers are held, and presses keys as you type or click.

Choose instead:

- `ShortcutRecorder`: Letting people set their own shortcut
- `CommandPalette`: Finding commands by name

### Audio and video

Package: `TKCode.Arc.Special`, `UseArcSpecial()`.

#### `VoiceOrb`

[Voice orb](https://docs.tkcode.si/components/voice-orb.md): A glowing voice-mode sphere that breathes at rest, ripples while it listens, swirls while it thinks and pulses as it speaks, with live captions and call controls.

Choose instead:

- `DictationButton`: Speech goes into a text field
- `SpeechPlayer`: A written answer is read aloud with a player
- `AiMascot`: The assistant needs a character rather than an abstract orb

#### `NowPlaying`

[Now playing](https://docs.tkcode.si/components/now-playing.md): A mini player bar that grows into a full player in one continuous morph, with a waveform scrubber and artwork that slides the way you skip.

Choose instead:

- `VoiceRecorder`: People record a short take and send it
- `Slider`: You need a value on a track, not a player

#### `VoiceRecorder`

[Voice recorder](https://docs.tkcode.si/components/voice-recorder.md): A voice note composer: record into a live waveform, review and scrub the take, then send it into the thread as a voice bubble.

Choose instead:

- `DictationButton`: Speech should become text
- `SpeechPlayer`: A written reply should be read aloud

### Surfaces

Package: `TKCode.Arc.Special`, `UseArcSpecial()`.

#### `SheetStack`

[Sheet stack](https://docs.tkcode.si/components/sheet-stack.md): Drill-down panels that rise over one another, keep the level below in view, drag away to close and turn into stacked dialogs on wide screens.

Choose instead:

- `BottomSheet`: one bottom panel with snap points.
- `Dialog`: a single modal question or form.
- `Drawer`: a side panel for navigation or details.

#### `WalletStack`

[Wallet stack](https://docs.tkcode.si/components/wallet-stack.md): A wallet of payment cards in real materials: fan the stack, flick through it and lift a card out to see its balance and recent activity.

Choose instead:

- `CardStack`: Content cards people swipe through
- `HoloCard`: One collectible-style card that tilts and flips
- `DataGrid`: Many accounts compared in columns

#### `ControlCenter`

[Control center](https://docs.tkcode.si/components/control-center.md): A quick settings panel whose tiles grow into their details, with a focus-session dial and volume and text-size meters that stretch at their ends.

Choose instead:

- `Switch`: One option, explained in place
- `Slider`: A precise numeric value
- `SegmentedControl`: One choice among a few, in a page or toolbar

#### `HoloCard`

[Holo card](https://docs.tkcode.si/components/holo-card.md): A collectible card drawn in perspective that follows the pointer with a shifting rainbow sheen, then turns over to reveal a second side.

Choose instead:

- `Card`: Content cards in a list or grid
- `WalletStack`: Several payment cards to browse and open

#### `CardToArticle`

[Card to article](https://docs.tkcode.si/components/card-to-article.md): Story cards that grow into full articles in one continuous morph and shrink back into their place when you pull them down.

Choose instead:

- `Card`: a content card whose details open in a quick look that grows out of it.
- `BottomSheet`: a sheet that slides up from the bottom and closes by dragging it down.
- `Dialog`: a modal dialog for decisions and forms.

#### `LinkUnfurl`

[Link unfurl](https://docs.tkcode.si/components/link-unfurl.md): A message composer that turns a pasted address into a link, shows it loading, then unrolls it into a preview card you can fold back or remove.

Choose instead:

- `MentionInput`: a text field with @people and #channel tokens and suggestions at the caret.
- `RichTextEditor`: a lightweight editor with formatting, for long text.
- `HoverCard`: previews a person or link on hover or focus without leaving the page.
- `TokenTextEditor`: the editor this composer builds on, for your own kinds of inline tokens.

### Glass

Package: `TKCode.Arc.Special`, `UseArcSpecial()`.

#### `GlassCard`

[Glass card](https://docs.tkcode.si/components/glass-card.md): A card of frosted glass that blurs what lies behind it, with a soft edge light and a sheen that follows the pointer or a tilt signal.

Choose instead:

- `Card`: Content cards on a plain page
- `HoloCard`: One card should feel like a physical collectible

#### `GlassMenu`

[Glass menu](https://docs.tkcode.si/components/glass-menu.md): A menu on frosted glass whose highlight glides from row to row under the pointer, with a soft glow that follows it along the row.

Choose instead:

- `DropdownMenu`: A full menu on a plain page
- `ContextMenu`: Commands on right-click

#### `GlassSegmented`

[Glass segmented](https://docs.tkcode.si/components/glass-segmented.md): A segmented control on frosted glass with a selection lens that stretches as it glides between segments and can be dragged.

Choose instead:

- `SegmentedControl`: The same choice on a plain page
- `Tabs`: Many views, or views with longer names

#### `GlassTabBar`

[Glass tab bar](https://docs.tkcode.si/components/glass-tab-bar.md): A floating bottom tab bar of frosted glass for app shells, with a selection lens that glides and stretches between tabs.

Choose instead:

- `GlassSegmented`: A few views or modes inside one screen
- `Tabs`: Views inside a page on a desktop layout

### Photos

Package: `TKCode.Arc.Special`, `UseArcSpecial()`.

#### `ProductGallery`

[Product gallery](https://docs.tkcode.si/components/product-gallery.md): The pictures of a product page. One large picture with a strip of thumbnails, a zoom that follows the mouse over the picture, and a swipe on touch screens.

Choose instead:

- `LightboxGallery`: Many photos to browse, each opened full screen
- `PhotoGrid`: A set of photos shown at their own shapes

#### `LightboxGallery`

[Lightbox gallery](https://docs.tkcode.si/components/lightbox-gallery.md): A grid of photos that opens full screen. The tile grows into the lightbox, arrows and swipes move between photos, and the wheel or a pinch zooms in.

Choose instead:

- `ProductGallery`: One item, several views, beside other content
- `PhotoGrid`: The set itself is the page

#### `PhotoGrid`

[Photo grid](https://docs.tkcode.si/components/photo-grid.md): Photos in justified rows of one height or in masonry columns. A selected photo opens wide in place, and every photo glides to its new spot when the grid changes.

Choose instead:

- `LightboxGallery`: Photos opened one by one, large
- `ProductGallery`: A few views of one item

#### `CoverFlow`

[Cover flow](https://docs.tkcode.si/components/cover-flow.md): A row of album or book covers in perspective. The centred cover faces you, the others turn toward it, and a flick coasts and snaps to a cover.

Choose instead:

- `Carousel`: Slides with content, one at a time
- `LightboxGallery`: Photos to look at closely

### Publishing

Package: `TKCode.Arc.Special`, `UseArcSpecial()`.

#### `MegaMenuMorph`

[Mega menu morph](https://docs.tkcode.si/components/mega-menu-morph.md): A site navigation bar whose one dropdown panel springs to each item's size and place as the pointer moves along the bar, with the content sliding in from the side it travelled to.

Choose instead:

- `DropdownMenu`: a menu of actions under a button.
- `SiteHeader`: a complete site header block with a logo, navigation and actions.
- `Tabs`: switches between views of one page.
- `Drawer`: holds the same destinations on small screens.

#### `TocProgress`

[Table of contents progress](https://docs.tkcode.si/components/table-of-contents-progress.md): A table of contents for a long article that highlights the section being read, fills a rail down the list as you scroll and jumps to any section; on narrow screens it folds into a progress button.

Choose instead:

- `Progress`: a plain progress bar.
- `Stepper`: progress through steps the user completes in order.
- `ScrollArea`: a scroll container with Arc scroll bars to hold the article.
- `Tabs`: switches between views instead of moving within one.

#### `ShareAccess`

[Share access](https://docs.tkcode.si/components/share-access.md): A document share dialog: invite people by email with a role, change or remove each person's access, choose who else can open the link and copy it.

Choose instead:

- `TagInput`: the address field on its own.
- `Select`: the role and scope pickers.
- `AvatarGroup`: shows who has access in a compact row.
- `CopyButton`: copies a value with feedback.
- `Dialog`: hosts the share dialog.

### Inputs

Package: `TKCode.Arc.Special`, `UseArcSpecial()`.

#### `EmojiPicker`

[Emoji picker](https://docs.tkcode.si/components/emoji-picker.md): Find an emoji by name or browse every category, with recently used emoji first, a skin tone for people and hands, and a grid you can move through with the keyboard.

Choose instead:

- `Popover`: You show a few fixed reactions of your own
- `SegmentedControl`: One of a few emoji-like choices is a setting

#### `ConfirmPopover`

[Confirm popover](https://docs.tkcode.si/components/confirm-popover.md): A small question next to the button that asked it, for actions such as delete; focus starts on Cancel, Escape backs out, and the work can run before it closes.

Choose instead:

- `UndoToast`: The action can be reverted for a few seconds
- `Dialog`: The decision needs details, input or more than two choices

#### `UndoToast`

[Undo toast](https://docs.tkcode.si/components/undo-toast.md): A toast for an action that can be taken back, with a countdown ring and an Undo button; the countdown holds while the pointer or focus is on it.

Choose instead:

- `ConfirmPopover`: The action cannot be reverted and needs a second press
- `Toast`: Only to confirm that something happened

### Docks and tabs

Package: `TKCode.Arc.Special`, `UseArcSpecial()`.

#### `ShareSheet`

[Share sheet](https://docs.tkcode.si/components/share-sheet.md): Sharing in place: the Share button stretches into a card to copy the item's link, set who may open it, post it to a channel or send it to a few people, and shrinks into a confirmation once sent.

Choose instead:

- `ShareAccess`: People and their roles are managed in a dialog
- `CopyButton`: Copying the link is all that is needed
- `ActionMorph`: A button grows into a small inline form for another action

#### `ActionMorph`

[Action morph](https://docs.tkcode.si/components/action-morph.md): A corner button for the few entries people add most: it opens into a short list of actions, the chosen action reshapes the same surface into a small form, and a successful save shrinks it to the button with a check mark.

Choose instead:

- `OrbitMenu`: A few actions run at once from one button
- `Dialog`: The task needs several fields or a confirmation

#### `MorphNav`

[Morph nav](https://docs.tkcode.si/components/morph-nav.md): A website's top bar in which sections, their link panels and search share one reshaping surface; it slims down once the page scrolls and gathers its sections into a single menu when narrow.

Choose instead:

- `Tabs`: A few views of one page should always be visible
- `LiquidTabBar`: An app has a few main areas to move between

#### `ToolDock`

[Tool dock](https://docs.tkcode.si/components/tool-dock.md): A floating toolbar for the tools and modes of an editor, such as a canvas: the tool in use keeps a tinted backdrop, hovering shows its name and key, and variants of one tool share a slot that opens into a tray.

Choose instead:

- `LiquidTabBar`: Places to go in an app
- `SegmentedControl`: Two to four options inside a form or a toolbar

#### `LiquidTabBar`

[Liquid tab bar](https://docs.tkcode.si/components/liquid-tab-bar.md): Glyph tabs for an app's main sections. A solid lens marks the chosen tab and travels to the next one, painting the tab beneath it in reverse colors so its outline glyph turns solid; it can also be dragged or flicked.

Choose instead:

- `Tabs`: Text tabs, many tabs, or tabs with panels
- `SegmentedControl`: A compact choice among a few views or filters

#### `OrbitMenu`

[Orbit menu](https://docs.tkcode.si/components/orbit-menu.md): Quick actions for one object, fanned out on an arc from a round button. A single press, drag and release runs one; a short tap leaves the arc open for clicking.

Choose instead:

- `DropdownMenu`: Actions need their names, or there are many
- `ActionMorph`: One action needs a field or a few options

#### `MagnifyDock`

[Magnify dock](https://docs.tkcode.si/components/magnify-dock.md): An app dock whose icons swell like a lens under the pointer, push their neighbours aside, show their names and bounce when launched.

Choose instead:

- `DockLayout`: An application needs dockable, resizable panes
- `SegmentedControl`: People switch between a few views

### Cursor

Package: `TKCode.Arc.Special`, `UseArcSpecial()`.

Decorative: effects and showpieces. Use one only when the brief asks for that effect, not for ordinary controls.

#### `DotGrid`

[Dot grid](https://docs.tkcode.si/components/dot-grid.md): A field of dots that swells away from the pointer like a lens and sends a ripple out from every click.

Choose instead:

- `GravityWell`: The grid itself is content: photos, avatars or logos
- `InkFluid`: You want a soft, organic background

#### `GravityWell`

[Gravity well](https://docs.tkcode.si/components/gravity-well.md): Tiles that lean toward the pointer, shrink and dim as if pulled into a well, with a click that rolls a shockwave through the grid.

Choose instead:

- `DotGrid`: You want a reactive background behind a headline
- `Carousel`: Each picture deserves a closer look

#### `InkFluid`

[Ink fluid](https://docs.tkcode.si/components/ink-fluid.md): A fluid simulation behind your content: the pointer stirs soft ink that swirls and fades, and a slow stir keeps it moving when nobody does.

Choose instead:

- `DotGrid`: You want something lighter and more precise
- `GravityWell`: The content itself should react

#### `ImageTrail`

[Image trail](https://docs.tkcode.si/components/image-trail.md): A surface where the pointer leaves a trail of pictures that pop in along its path, rest for a moment and sink away.

Choose instead:

- `GravityWell`: Many small pictures should stay in a grid and react
- `Carousel`: Each picture deserves a closer look

### AI

Package: `TKCode.Arc.Special`, `UseArcSpecial()`.

#### `AgentStatus`

[Agent status](https://docs.tkcode.si/components/agent-status.md): A live status pill for a running agent: its mark in a spinning ring, the current step and a timer, opening into the recent steps with pause, stop and approval controls.

Choose instead:

- `ToolCall`: You list calls in a transcript
- `AgentPlan`: The user edits and approves the steps first
- `AgentTimeline`: Several agents and handoffs share a time axis
- `Alert`: You report a real job's state in text

#### `ToolCall`

[Tool call](https://docs.tkcode.si/components/tool-call.md): A tool call row for an agent transcript: the tool, what it did and how it went, opening into the call's input and output, with approval and retry in place.

Choose instead:

- `AgentStatus` for the live status of a whole run.
- `AgentPlan` for the plan an agent writes before it acts.
- `AgentTimeline` for a replay of a multi-agent run on one time axis.

#### `AgentPlan`

[Agent plan](https://docs.tkcode.si/components/agent-plan.md): An agent's plan as an editable checklist: reorder, rename and add steps while it is a draft, then follow the run step by step once it is approved.

Choose instead:

- `AgentStatus` for a compact live status of one running agent.
- `ToolCall` for a single tool call with its input, output and approval.
- `AgentTimeline` for the time axis of an orchestrated run.
- `ContextWindow` for how much of a model's context a run uses.
- `ChatThread` when you show the conversation itself.

#### `AgentTimeline`

[Agent timeline](https://docs.tkcode.si/components/agent-timeline.md): A replay of a multi-agent run on one time axis: each agent's thinking, tool calls and waiting, the handoffs between them, and the time, tokens and cost.

Choose instead:

- `AgentStatus`: You show what one running agent is doing now
- `ToolCall`: People need one call's input and output
- `AgentPlan`: The story is the plan, not the timing
- `ContextWindow`: The question is how much of the context is used
- `AgentLoop`: You explain the agent loop with an invented story

#### `ContextWindow`

[Context window](https://docs.tkcode.si/components/context-window.md): A model's context window as a grid of 200 cells that fills part by part, with a compaction threshold, a legend and actions that show what still fits.

Choose instead:

- `Progress`: One number against one limit is enough
- `PromptCache`: You explain caching rather than budgeting
- `AgentLoop`: You explain how an agent works, not what fills its window

#### `ReasoningBlock`

[Reasoning block](https://docs.tkcode.si/components/reasoning-block.md): The collapsible thinking block of an AI reply: a card whose label counts the seconds while the model thinks, with the latest reasoning streaming under it, and the full reasoning as steps on a quiet rail once it has finished.

Choose instead:

- `ToolCall` for the tool calls an agent makes.
- `AgentPlan` for the plan an agent writes before it acts.
- `AgentStatus` for the live status of a whole run.

#### `SourceCards`

[Source cards](https://docs.tkcode.si/components/source-cards.md): A row of cited sources under an AI answer: cards stream into reserved slots while the model searches, the overflow collapses into a stack of site marks, hovering lifts a preview with the passage, and an inline [n] citation highlights its card.

Choose instead:

- `ToolCall` for the tool calls an agent makes.
- `AgentPlan` for the plan an agent follows while it searches.
- `AgentStatus` for the live status of a whole run.

#### `ModelCard`

[Model card](https://docs.tkcode.si/components/model-card.md): A model details card where switching models rolls every price, limit and score in place, a volume slider estimates the monthly cost, benchmark bars show each model's rank, and Compare crossfades to a side by side table against any rival.

Choose instead:

- `ContextWindow` for how full a live conversation's context is.
- `CopyButton`, `Switch`, `Slider` and `SegmentedControl`, which the card uses.
- `DropdownMenu` for the rival menu.

#### `AiWorkflow`

[AI workflow](https://docs.tkcode.si/components/ai-workflow.md): An automation card where a trigger, an AI step, a branch and actions sit on one rail, a test run glides down it opening each step's output, and steps are added from a compact command menu.

Choose instead:

- `AgentPlan` for the plan an agent writes before it acts.
- `ToolCall` for a single tool call in an agent transcript.
- `AgentStatus` for the live status of a whole agent run.
- `WorkflowCanvas` for large free-form workflow graphs.

#### `CodeSuggestion`

[Code suggestion](https://docs.tkcode.si/components/code-suggestion.md): An AI code edit suggestion where the proposed changes stream into a small editor panel as inline diff hunks, and the person accepts or rejects each one, or all at once with Cmd or Ctrl + Enter.

Choose instead:

- `CodeBlock` for code without changes.
- `ToolCall` for agent steps that are not file edits.
- `AgentPlan` for the plan an agent writes before it edits anything.

#### `GhostText`

[Ghost text](https://docs.tkcode.si/components/ghost-text.md): An inline AI autocomplete where muted ghost text continues the sentence at the caret: Tab accepts it in place, Cmd+Right takes one word, Escape dismisses it, and a calm chip shows the model behind it.

Choose instead:

- `Textarea` and `Input` for plain text fields.
- `MentionInput` for @ mentions inside a message.
- `TextShimmer` for the calm light of the Thinking state.
- `ToolCall` and `AgentStatus` for the rest of an AI reply.

#### `ImageGeneration`

[Image generation](https://docs.tkcode.si/components/image-generation.md): An image generation card where four images resolve as a pixel mosaic, from coarse colour blocks to full detail, each with its own progress ring; pick one to upscale, vary or download.

Choose instead:

- `ContextWindow` for how much of a model's window a session uses.
- `ToolCall` for the tool calls an agent makes.
- `AgentStatus` for the live status of a running agent.

#### `DictationButton`

[Dictation button](https://docs.tkcode.si/components/dictation-button.md): A chat composer with voice input: the mic springs into a recording pill with a live waveform, a timer, cancel and Insert, and words stream into the field as you speak, muted until the recognizer settles them.

Choose instead:

- `AiComposer` for a full prompt box with attachments, tools and a model menu.
- `ToolCall` and `AgentStatus` for what the agent does with the message.
- `Tooltip` for the names of the icon buttons.

#### `SpeechPlayer`

[Speech player](https://docs.tkcode.si/components/speech-player.md): A read-aloud player for AI replies: Read aloud turns into a compact player with play, a scrubbable progress bar, speed and a voice picker, and a highlight follows the spoken word through the reply.

Choose instead:

- `AgentStatus` for the live status of an agent while it works on the reply.
- `ToolCall` for the tools an agent called while answering.
- `CopyButton` for the copy action in a message row.

#### `MeetingSummary`

[Meeting summary](https://docs.tkcode.si/components/meeting-summary.md): AI notes for a call: the platform, attendees and length, then Summary, Decisions and Action items that stream in, each line linked to its transcript quote and each task ready to check off or send to a tracker.

Choose instead:

- `ToolCall` for the tool calls an agent makes.
- `AgentStatus` for the live status of a running agent.
- `Checkbox` for a plain checklist.
- `Avatar` and `AvatarGroup` for people.
- `CopyButton` for copying a value with confirmation.

#### `ReplyDraft`

[Reply draft](https://docs.tkcode.si/components/reply-draft.md): An AI reply drafter under a received email: quick replies steer a fresh streaming draft, tone and length rewrite it with one crossfade, and the reader edits it before Insert.

Choose instead:

- `Textarea` for a plain multiline field the person writes in themselves.
- `ToolCall` and `AgentStatus` for what an agent is doing.
- `SegmentedControl` for switching between a small set of views.

#### `AgentHandoff`

[Agent handoff](https://docs.tkcode.si/components/agent-handoff.md): A support chat where an AI assistant hands off to a person: a card shows the summary it passes to the team and the typical wait, then the person joins, with a thin timeline marking each step.

Choose instead:

- `ChatThread` for a chat with one assistant or between people.
- `AgentTimeline` for the steps of a multi-agent run.
- `ToolCall` for the tool calls an agent makes.

#### `PiiRedaction`

[PII redaction](https://docs.tkcode.si/components/pii-redaction.md): A guardrail card where personal data is redacted before the prompt reaches the model, and the reply comes back with the original values put back.

Choose instead:

- `ToolCall` for an arbitrary tool step in a transcript.
- `AgentStatus` for the live status of a whole agent run.
- `Switch` for the toggle on its own.

#### `ResponseFeedback`

[Response feedback](https://docs.tkcode.si/components/response-feedback.md): A feedback control for AI replies: thumbs down opens an inline panel with reason chips and a note, thumbs up asks what was good, and a submit shows a short thank-you before folding back into the row.

Choose instead:

- `ReasoningBlock` for the model's thinking above the reply.
- `ToolCall` for the tools an agent called.
- `CopyButton` for the copy action in your own rows.

#### `LlmCostCalculator`

[LLM cost calculator](https://docs.tkcode.si/components/llm-cost-calculator.md): A pricing calculator for LLM workloads: set tokens per request, requests per day and prompt caching, and the models re-rank by monthly cost as bars glide and prices roll.

Choose instead:

- `ContextWindow` for the live token usage of one conversation.
- `AgentTimeline` for the time, tokens and cost of one agent run.
- `Slider` and `SegmentedControl`, which the panel uses for its inputs.

#### `ProviderKeys`

[Provider keys](https://docs.tkcode.si/components/provider-keys.md): A settings card for bring-your-own-key AI products: each provider's masked key, status and last use, with reveal, copy, rotate and remove with undo, and an inline form that tests a new key before saving.

Choose instead:

- `CopyButton` for copying a single value with confirmation.
- `Input` for a single line field with a label and an error.
- `ContextWindow` and `AgentStatus` for other parts of an AI product's settings and runs.

#### `GenerationStats`

[Generation stats](https://docs.tkcode.si/components/generation-stats.md): A live stats strip for a streaming model response: time to first token, speed with a sparkline, output tokens and cost count up, then settle and open into a latency and token cost breakdown.

Choose instead:

- `ContextWindow` for how much of a model's context a conversation has used.
- `AgentStatus` for the live status of a long running agent.
- `ToolCall` for the tool calls an agent makes.

#### `AiTranslate`

[AI translate](https://docs.tkcode.si/components/ai-translate.md): A message card where picking a language streams the AI translation in place, sentence by sentence over the dimmed original, with a detected-language chip, a Show original toggle and a status line.

Choose instead:

- `ToolCall` for the tool calls an agent makes in the same transcript.
- `DropdownMenu` for a focused list of actions on a trigger.
- `Badge` for small labels like the language chip.

#### `TldrToggle`

[TL;DR toggle](https://docs.tkcode.si/components/tldr-toggle.md): An article card that streams an AI summary or key points in place of the article, with a length slider and key points that jump back to their paragraphs.

Choose instead:

- `ReasoningBlock` for the thinking of an AI reply.
- `SegmentedControl` and `Slider`, which the card uses for the mode and the length.
- `CopyButton` for copying a value with immediate confirmation.
- `ToolCall` for the tool calls of an agent transcript.

#### `ConnectorSetup`

[Connector setup](https://docs.tkcode.si/components/connector-setup.md): A "Connect your tools" card for an AI assistant: each app connects inline through redirect, authorize and a first sync with a progress hairline, then lists the scopes it was granted and offers Disconnect with an inline confirmation.

Choose instead:

- `ToolCall` for a tool the agent is calling right now, with approval in place.
- `AgentStatus` for the live status of a whole agent run.
- `ConfirmMorph` for a single destructive button that asks in place.

#### `SmartFormFill`

[Smart form fill](https://docs.tkcode.si/components/smart-form-fill.md): A paste-to-fill form card: AI reads an email signature or messy notes and fills a contact form field by field, with a confidence dot per value, its source lit up in the text, review for guesses and Undo.

Choose instead:

- `Input` and `Textarea` for the fields the card is built from.
- `ToolCall` for showing what an agent did with a tool.
- `ContextWindow` for how much of a model's context a conversation uses.

#### `EnrichColumn`

[Enrich column](https://docs.tkcode.si/components/enrich-column.md): An AI enrichment column for a data table, where one prompt runs down every row and each cell shimmers while it works, then settles into a value with its source or a failure you can retry.

Choose instead:

- `ToolCall` for the tool calls an agent makes.
- `AgentStatus` for the live status of a whole run.
- `Table` for a sortable, selectable data table without AI.

#### `TicketRouter`

[Ticket router](https://docs.tkcode.si/components/ticket-router.md): Support messages arrive one at a time, an AI classifier labels intent, sentiment and confidence, and each ticket travels into a team lane with an assignee or waits in a review lane for one click.

Choose instead:

- `AgentStatus` for the live status of one running agent.
- `ToolCall` for a single tool step in a transcript.
- `AgentPlan` for an agent's plan as a checklist.

#### `AskYourData`

[Ask your data](https://docs.tkcode.si/components/ask-your-data.md): A natural language to chart card: the question goes in, the SQL streams into a collapsible, syntax tinted panel, the query runs with a rolling row count, and the answer builds as stacked bars, lines or a table with a one line insight underneath.

Choose instead:

- `BarChart` and `LineChart` for a fixed query with no question to ask.
- `ToolCall` for a database query as one step of an agent transcript.
- `ReasoningBlock` for the model's thinking above an answer.

#### `AgentCursor`

[Agent cursor](https://docs.tkcode.si/components/agent-cursor.md): A live document where an AI agent edits like a collaborator: its labeled cursor selects, rewrites and fixes text while a teammate reads along, and the changes stay tinted until someone accepts or undoes them.

Choose instead:

- `AgentStatus` for the live status of a whole run.
- `ToolCall` for the tool calls an agent makes.
- `AgentPlan` for the plan an agent writes before it acts.

#### `ProviderStatus`

[Provider status](https://docs.tkcode.si/components/provider-status.md): A status card for the AI providers your product depends on: health as an icon and label, median latency and a 30 day uptime bar with a tooltip per day, incidents that open into their updates, and a visible countdown to the next check.

Choose instead:

- `AgentStatus` for the live status of one agent run.
- `ToolCall` for a tool call in an agent transcript.
- `Tooltip` for short supporting text.

#### `TrainingRun`

[Training run](https://docs.tkcode.si/components/training-run.md): A fine-tuning job card where a live train and validation loss curve draws across a fixed step axis that doubles as the epoch progress bar, with the learning rate, elapsed time, ETA, recent events, pause and cancel, and results with Deploy.

Choose instead:

- `AgentStatus` for the live status of an agent run.
- `ToolCall` for one tool call in an agent transcript.
- `LineChart` for a general multi-series chart.
- `CopyButton` for copying a value with confirmation.

#### `DesignToCode`

[Design to code](https://docs.tkcode.si/components/design-to-code.md): A screenshot-to-code card: a scan line finds the layout regions of a dropped screenshot or design file frame, then code streams in beside it, linked region by region, with a live preview one tab away.

Choose instead:

- `CodeBlock`: The code is finished and the design is not part of the story
- `ToolCall`: The generation is one step in an agent transcript
- `AgentStatus`: Only the progress of a run matters

#### `AiCommandPalette`

[AI command](https://docs.tkcode.si/components/ai-command.md): A Cmd+K command palette with an AI mode: search pages and actions, or press Tab to ask, and the answer streams in place with numbered sources and next steps that run from the list.

Choose instead:

- `CommandPalette` (block) for a command menu without AI.
- `ToolCall` for the tool calls an agent makes.
- `AgentStatus` for the live status of a running agent.

#### `StarterPrompts`

[Starter prompts](https://docs.tkcode.si/components/starter-prompts.md): A greeting and starter cards for the empty state of an AI app, with category tabs, a shuffle that crossfades the cards, and a composer that a picked card fills.

Choose instead:

- `AgentStatus` for the live status of an agent once a run starts.
- `ToolCall` for the tool calls an agent makes.
- `Tabs` and `SegmentedControl` for switching views elsewhere.
- `EmptyState` for a useful next step when there is nothing to show yet.

#### `AiMascot`

[AI mascot](https://docs.tkcode.si/components/ai-mascot.md): A small assistant character that shows what the AI is doing: it breathes when idle, leans in to listen, watches its dot orbit while thinking, reads along as it writes, squints when done and shakes once on an error.

Choose instead:

- `AgentStatus` for the steps, tools and elapsed time of a running agent.
- `ToolCall` for one tool call in an agent transcript.
- `ContextWindow` for what fills a model's context window.

#### `ImageReveal`

[Image reveal](https://docs.tkcode.si/components/image-reveal.md): An image generation canvas where a soft, blurred preview made from the image's own colors sharpens top to bottom behind a soft-edged band, with fine film grain, a translucent progress pill and calm queued and error states.

Choose instead:

- `AgentStatus` for the live status of an agent run.
- `ToolCall` for the tool calls an agent makes.
- `ReasoningBlock` for the thinking part of an AI reply.

#### `AiSpark`

[AI spark](https://docs.tkcode.si/components/ai-spark.md): An animated spark mark for AI status: four tapered rays and four lighter diagonals breathe at rest, ripple while thinking, pulse like a heartbeat while writing, then gather and settle when done.

Choose instead:

- `AgentStatus` for the live status of a whole agent run.
- `ToolCall` for the tool calls an agent makes.
- `AgentPlan` for the plan an agent writes before it acts.

#### `SketchToImage`

[Sketch to image](https://docs.tkcode.si/components/sketch-to-image.md): An image generation visual that paints the way an artist does: pencil strokes sketch the scene, a round brush blocks in flat colors region by region, grain and warm light refine it, and it resolves into the finished picture.

Choose instead:

- `ToolCall` for the actions an agent takes while it works.
- `AgentStatus` for the live status of a whole run.
- `SegmentedControl` to switch between a few related views.

#### `BuildingBlocks`

[Building blocks](https://docs.tkcode.si/components/building-blocks.md): A loading visual for AI app builders: rounded blocks snap into a tiny app layout with no bounce, fill with content and pick up the accent while the label steps from Laying out to Ready.

Choose instead:

- `AgentStatus` for the live status of an agent run with real steps.
- `AgentPlan` for a plan an agent follows.
- `Skeleton` for placeholders that mirror a page's real layout.

#### `PixelMascot`

[Pixel mascot](https://docs.tkcode.si/components/pixel-mascot.md): A pixel-art robot that shows what an AI assistant is doing. It idles, thinks, types, celebrates and errors in frame-stepped sprite animations, and stays crisp at every integer size from 24px to 192px.

Choose instead:

- `AgentStatus`: You need the agent's current step and elapsed time, not a mood
- `TextShimmer`: A calm label is enough, or alongside the mascot for the detail
- `ReasoningBlock`: You show what the model is thinking, not just that it thinks
- `ArcSpinner`: Space is tight and a character would be noise

#### `GhostMascot`

[Ghost mascot](https://docs.tkcode.si/components/ghost-mascot.md): A floating ghost mascot whose hem ripples while it hovers: it blinks when idle, listens, thinks under a swirl, writes with a tiny pen, sparkles when done and wobbles on an error.

Choose instead:

- `AgentStatus` for the steps, tools and elapsed time of an agent run.
- `ToolCall` for the tool calls an agent makes.
- `AgentPlan` for the plan an agent writes before it acts.

#### `CubeMascot`

[Cube mascot](https://docs.tkcode.si/components/cube-mascot.md): An isometric cube mascot whose shaded faces and painted-on face show what the assistant is doing: it turns in eased quarter turns while thinking, prints lines onto the floor while writing, settles with a sparkle when done and shakes once on error.

Choose instead:

- `AgentStatus` for the steps, tools and elapsed time of a run.
- `ToolCall` for the tool calls an agent makes.
- `ContextWindow` for how much of a model's context is in use.

#### `ToneTuner`

[Tone tuner](https://docs.tkcode.si/components/tone-tuner.md): A brand voice card where two sliders (formality and detail) and voice chips rewrite a customer reply: each changed sentence crossfades in place, new words can be highlighted against the original, and Copy takes the current version.

Choose instead:

- `Slider` for the formality and detail dials on their own.
- `Switch` for settings that take effect immediately.
- `CopyButton` for copying a value with confirmation.
- `AgentStatus` and `ToolCall` for the rest of an AI conversation.

#### `UpgradePrompt`

[Upgrade prompt](https://docs.tkcode.si/components/upgrade-prompt.md): An upgrade nudge for the moment someone hits a limit, with a usage meter, a rolling price with a monthly and yearly toggle, three concrete unlocks and a success state, in a card that never changes size.

Choose instead:

- `BillingToggle`: You build a pricing page with several plans
- `Progress`: You only report usage
- `ContextWindow`: The limit is a model's context, not a plan

#### `ReferralCard`

[Referral card](https://docs.tkcode.si/components/referral-card.md): A give-and-get referral card where people copy or share their invite link, invite friends by email as chips, and watch invites move from invited to signed up to earned, with the credit total counting up and a milestone reward unlocking.

Choose instead:

- `CopyButton` for copying a single value with confirmation.
- `TagInput` for free-form tags without addresses or sending.
- `Avatar` for the people in the list.
- `AgentStatus` for another compact live status card.

#### `TrialBanner`

[Trial banner](https://docs.tkcode.si/components/trial-banner.md): A trial status banner where a ring counts down the days left, the copy names what the workspace loses, and the upgrade path is one click away, as a slim banner, a sidebar card or a header pill.

Choose instead:

- `ContextWindow` for showing how much of a budget is used.
- `AgentStatus` for a live status pill.

#### `TeamSwitcher`

[Team switcher](https://docs.tkcode.si/components/team-switcher.md): A workspace switcher: the trigger shows the current workspace's logo and plan, and the menu searches your workspaces, shows your role and a Cmd/Ctrl+number shortcut for each, and creates or joins one inline.

Choose instead:

- `DropdownMenu` for a focused list of actions anchored to a trigger.
- `Popover` for a small anchored surface.
- `Avatar` for a compact marker of a person.

#### `LiveVisitors`

[Live visitors](https://docs.tkcode.si/components/live-visitors.md): A realtime visitors card where the live count rolls digit by digit, new arrivals ping in on a dotted world map, the top pages reorder with bars, and signups and upgrades tick in.

Choose instead:

- `AgentStatus` for the live status of a running agent.
- `ContextWindow` for another live, self-playing data card.
- `AgentTimeline` for a replay of a run with counters that roll as it plays.

#### `SocialProofToast`

[Social proof toast](https://docs.tkcode.si/components/social-proof-toast.md): A stack of social proof notifications for landing and pricing pages, where recent trials, upgrades and verified purchases from people and companies arrive every few seconds; it pauses and fans out on hover, and visitors can dismiss any toast.

Choose instead:

- `Toast` for a brief confirmation of the visitor's own action.
- `Avatar` for the people in the feed.

#### `InstallSnippet`

[Install snippet](https://docs.tkcode.si/components/install-snippet.md): A quickstart card where framework tabs, three numbered steps and highlighted snippets take a developer from install to the first event, and Generate key wipes a fresh key into place.

Choose instead:

- `CodeBlock` for a single code sample with copy.
- `CopyButton` for copying one value.
- `ProviderKeys` for showing and rotating keys a person already has.
- `Tabs` for switching related content in one place.

### Illustrations

Decorative: effects and showpieces. Use one only when the brief asks for that effect, not for ordinary controls.

#### `DataFlow`

[Data flow](https://docs.tkcode.si/components/data-flow.md): Events stream from their sources through a queue and a batch transform into a warehouse and live dashboards.

Choose instead:

- `LineChart` / `BarChart`: You plot real measurements over time
- `Stepper`: The user moves through a fixed sequence with Next and Back
- `Timeline`: You show a history of events in order, with their times
- `Alert`: You state the status of a real pipeline or job in text
- `PaymentFlow`: The story is one request that is approved or declined
- `VectorSearch`: The story is a question answered by its nearest documents

#### `PaymentFlow`

[Payment flow](https://docs.tkcode.si/components/payment-flow.md): A card payment from checkout through tokenization, authorization and the issuer's decision to settlement.

Choose instead:

- `MoneyInput`: The customer types an amount that must be parsed and formatted
- `Alert`: You state that a payment failed, or that a service is down, in text
- `Timeline`: You show the events of one real transaction in order, with their times
- `DataGrid`: You list past payments with amounts, dates and decline codes
- `BarChart` / `LineChart`: You plot revenue, volume or decline rates over time
- `Stepper`: The user moves through the steps of a checkout
- `MultiRegionFailover`: The story is about a region failing while the service stays available

#### `MultiRegionFailover`

[Multi-region failover](https://docs.tkcode.si/components/multi-region-failover.md): A global load balancer shifts traffic to a standby region and promotes its database when the primary region goes down.

Choose instead:

- `Alert`: You state the status of a real service or incident in text
- `Stepper`: The runbook steps are a sequence the operator moves through
- `Timeline`: You show what happened during a real incident, in order and with times
- `LineChart` / `Gauge`: You plot measured uptime, latency or error rates
- `DataGrid`: You list the health of every region or every check in a table
- `PaymentFlow`: The story is one payment request that depends on the service
- `DataFlow`: The story is events moving from sources to a warehouse

#### `VectorSearch`

[Vector search](https://docs.tkcode.si/components/vector-search.md): A question is embedded as a vector and answered with its nearest documents by cosine similarity.

Choose instead:

- `SearchField`: The reader types a question into your product and your own search service answers it
- `ExpandingSearch`: Search sits in a page header and opens on demand
- `Table`: The results are a long list that people sort, filter or export
- `DataFlow`: The story is how documents are collected, validated and stored
- `LineChart`: The values are measurements that people compare over time
- `Card`: A static explanation is enough and an illustration would compete with the page

#### `AgentLoop`

[Agent loop](https://docs.tkcode.si/components/agent-loop.md) (`TKCode.Arc.Special`, `UseArcSpecial()`): An agent gathers context, calls tools and checks the result, going round the loop until the task is done.

Choose instead:

- `ChatThread`: You show a real conversation with an agent, message by message
- `Timeline`: You list what a real run did, in order, with times
- `Alert`: You report the state of a real job in text
- `ReasoningTree`: The story is choosing between candidate thoughts
- `DataFlow`: The story is data moving through a pipeline

#### `MixtureOfExperts`

[Mixture of experts](https://docs.tkcode.si/components/mixture-of-experts.md) (`TKCode.Arc.Special`, `UseArcSpecial()`): A router scores every expert for each token and sends it to its top choices, whose outputs blend into the result.

Choose instead:

- `BarChart`: You plot the measured load of each expert
- `Progress`: You show how full one real resource is
- `DataFlow`: The story is events moving through a data pipeline
- `VectorSearch`: The story is a question answered by its nearest documents

#### `SpeculativeDecoding`

[Speculative decoding](https://docs.tkcode.si/components/speculative-decoding.md) (`TKCode.Arc.Special`, `UseArcSpecial()`): A small draft model guesses a few tokens ahead and the large model checks them in one pass, keeping the ones it agrees with.

Choose instead:

- `MarkdownStream`: You show an answer streaming to the reader
- `MixtureOfExperts`: The story is how a model routes each token inside one pass
- `PromptCache`: The story is how repeated prompts become cheaper
- `LineChart`: You plot real latency or throughput measurements

#### `PromptCache`

[Prompt cache](https://docs.tkcode.si/components/prompt-cache.md) (`TKCode.Arc.Special`, `UseArcSpecial()`): Requests that share a prompt prefix read it from the cache instead of processing it again, and the savings add up.

Choose instead:

- `SpeculativeDecoding`: You explain how a draft model speeds up generation
- `AgentLoop`: You explain an agent's cycle of gathering context, acting and checking
- `DataFlow`: You explain how events move through a data platform
- `LineChart` / `BarChart`: You plot a real cache hit rate or real costs over time
- `UsageMeter`: You show how much of a real quota is used

#### `ReasoningTree`

[Reasoning tree](https://docs.tkcode.si/components/reasoning-tree.md) (`TKCode.Arc.Special`, `UseArcSpecial()`): A search over candidate thoughts: each is scored, weak branches are pruned, the best expand and the winning path draws in.

Choose instead:

- `Timeline`: You show what an agent really did, in order
- `ChatThread`: You show a conversation with an assistant
- `DataFlow`: You explain how data moves through a pipeline
- `VectorSearch`: You explain how a question finds its nearest documents

#### `DnsResolution`

[DNS resolution](https://docs.tkcode.si/components/dns-resolution.md) (`TKCode.Arc.Special`, `UseArcSpecial()`): A browser asks its resolver for a name, the resolver walks from a root server to the domain's own name server, caches the answer and replies from the cache next time.

Choose instead:

- `PaymentFlow`: The story is a card payment between parties
- `MultiRegionFailover`: The story is traffic moving between regions
- `DataFlow`: The story is events flowing through a pipeline

#### `ModelTraining`

[Model training](https://docs.tkcode.si/components/model-training.md) (`TKCode.Arc.Special`, `UseArcSpecial()`): A training loop step by step; a batch flows forward to a prediction, the loss is measured and flows back, the weights move and the loss curve falls.

Choose instead:

- `TrainingRun`: You show a real fine-tuning job with its live loss
- `MixtureOfExperts`: The story is how a model routes tokens to experts
- `LineChart`: You plot measured losses

#### `BranchGraph`

[Branch graph](https://docs.tkcode.si/components/branch-graph.md) (`TKCode.Arc.Special`, `UseArcSpecial()`): A git-style history drawn commit by commit; branches split off into their own lanes and merge back, with branch and tag labels and each commit's history on selection.

Choose instead:

- `Timeline`: Events in order, without branches
- `ReasoningTree`: The story is a search that branches and prunes
- `AgentTimeline`: Several agents working over time

### Mobile

Package: `TKCode.Arc.Mobile`, `UseArcMobile()`.

XAML namespace: `xmlns:arcm="https://github.com/AIDotNet/TKCode.Arc.Mobile"`. The controls are `TKCode.Arc.Mobile.Button`, `.Page` and so on, written `arcm:Button`; the API tables call them `MobileButton` so they do not clash with the desktop names.

#### `arcm:Page`

[Mobile page](https://docs.tkcode.si/components/mobile-page.md): A phone screen: a header, the content and a footer laid out inside the device's safe area.

Choose instead:

- `MobileNavbar`: the page's top bar.
- `MobileTabbar`: the page's bottom bar.
- `MobileButton` and `MobileSwitch`: touch controls for the content.

#### `arcm:Navbar`

[Mobile navbar](https://docs.tkcode.si/components/mobile-navbar.md): The 44 px top bar of a page: a leading slot, a centered title and a trailing slot for actions.

Choose instead:

- `MobilePage`: puts the navbar in its `Header`.
- `MobileButton`: the usual content of the slots.
- `MobileTabbar`: the bottom bar.

#### `arcm:Toolbar`

[Mobile toolbar](https://docs.tkcode.si/components/mobile-toolbar.md): The 44 px bottom action bar of a page: plain actions that share the width, or leading, center and trailing slots.

Choose instead:

- `MobilePage`: puts the toolbar in its `Footer`.
- `MobileButton`: the usual content, with `Variant="Plain"`.
- `MobileTabbar`: the bar for moving between areas, often just below the toolbar.
- `MobileSheet`: for the actions that do not fit.

#### `arcm:Tabbar`

[Mobile tabbar](https://docs.tkcode.si/components/mobile-tabbar.md): The bottom tab bar of a page: icon-over-label tabs that share the width, with the selected one highlighted.

Choose instead:

- `MobilePage`: puts the tabbar in its `Footer`.
- `MobileNavbar`: the top bar.

#### `arcm:NavigationStack`

[Mobile navigation stack](https://docs.tkcode.si/components/mobile-navigation-stack.md): A stack of pages: a pushed page slides in over the one below, and a swipe from the left edge or a back button slides it away.

Choose instead:

- `MobileNavbar`: its `BackCommand` binds to the stack's `BackCommand`.
- `MobilePage`: the usual page.
- `MobileSheet`: for a short task that stays on the current page.

#### `arcm:ListGroup`

[Mobile list](https://docs.tkcode.si/components/mobile-list.md): Grouped rows for settings and menus: icon, title, subtitle, a value or control at the end and a chevron.

Choose instead:

- `MobilePage`: a scrolling page holds the groups.
- `MobileSwitch`: the usual `Trailing` control for a setting.
- `MobileNavbar`: the top bar, with a large title for a root settings screen.
- `MobilePicker`: a row that shows a value and opens its choices in an action sheet.
- `MobileRadioCards`: a card grid that fits in a `ListCell`.

#### `arcm:PullToRefresh`

[Mobile pull to refresh](https://docs.tkcode.si/components/mobile-pull-to-refresh.md): Pull scrollable content down at its top to refresh it, with rubber-band resistance, a spinner and a spring back.

Choose instead:

- `MobileListGroup`: the usual content.
- `MobilePage`: holds the refreshed screen.
- `MobileNavbar`: the bar above it.

#### `arcm:Dialog`

[Mobile dialog](https://docs.tkcode.si/components/mobile-dialog.md): A centered alert or confirmation dialog with a title, a message and up to three actions, over a scrim.

Choose instead:

- `MobilePage`: the `Overlay` slot holds the dialog.
- `MobileButton`: the actions, and the usual way to open it.
- `MobileSheet`: for choices and forms.
- `MobileToast`: for messages that need no answer.

#### `arcm:Toast`

[Mobile toast](https://docs.tkcode.si/components/mobile-toast.md): A transient message that slides up near the bottom, leaves by itself and can be swiped away.

Choose instead:

- `MobilePage`: the `Overlay` slot holds the toast, and its footer and safe area decide where the toast sits.
- `MobileDialog`: for a decision.
- `MobileSheet`: for choices and forms.
- `MobileTabbar`: the toast rises above it.

#### `arcm:Sheet`

[Mobile sheet](https://docs.tkcode.si/components/mobile-sheet.md): A bottom sheet that rises over a page with a scrim and can rest at several heights, closed by tapping the scrim, pulling the handle down or flicking it.

Choose instead:

- `MobilePage`: the `Overlay` slot holds the sheet.
- `MobileListGroup`: the usual content of an action sheet.
- `MobileButton`: the usual way to open it.
- `MobileActionSheet`: a ready-made list of actions with a Cancel row.

#### `arcm:ActionSheet`

[Mobile action sheet](https://docs.tkcode.si/components/mobile-action-sheet.md): A bottom list of actions with an optional destructive row and a separate Cancel row, closed by choosing a row, tapping the scrim or pulling it down.

Choose instead:

- `MobileSheet`: the panel it is built on, for content that is not a list of actions.
- `MobilePage`: the `Overlay` slot holds the action sheet.
- `MobileButton`: the usual way to open it.

#### `arcm:Button`

[Mobile button](https://docs.tkcode.si/components/mobile-button.md): A touch-first button with a press state instead of a hover state and a 44 px minimum touch target.

Choose instead:

- `MobileSwitch`: a toggle for settings.
- `MobileNavbar`: buttons go in its slots.
- `MobilePage`: the screen a button sits on.

#### `arcm:Switch`

[Mobile switch](https://docs.tkcode.si/components/mobile-switch.md): A 51 by 31 toggle for settings that take effect at once, with a spring thumb and a 44 px hit area.

Choose instead:

- `MobileButton`: for actions.
- `MobilePage`: the screen a settings list sits on.

#### `arcm:TextField`

[Mobile text field](https://docs.tkcode.si/components/mobile-text-field.md): A 44 px filled text field with an optional icon and a clear button, whose border takes the accent color while focused.

Choose instead:

- `MobileSearchbar`: a text field made for search.
- `MobilePage`: the screen a form sits in.
- `MobileButton`: the usual way to submit a form.

#### `arcm:Searchbar`

[Mobile search bar](https://docs.tkcode.si/components/mobile-searchbar.md): A pill-shaped text field with a search glyph, a clear button and a Search key that raises Submitted.

Choose instead:

- `MobileTextField`: the field it is built on.
- `MobileNavbar`: the bar the search bar usually sits under.
- `MobileListGroup`: the usual list of results.

#### `arcm:Checkbox`

[Mobile checkbox](https://docs.tkcode.si/components/mobile-checkbox.md): A 22 px rounded checkbox in a 44 px row, with a check, an indeterminate dash and no hover state.

Choose instead:

- `MobileSwitch`: for a setting that takes effect at once.
- `MobileListGroup`: rows that can hold a checkbox in their trailing content.
- `MobileButton`: the usual way to submit a form.

#### `arcm:Radio`

[Mobile radio](https://docs.tkcode.si/components/mobile-radio.md): A 22 px radio in a 44 px row whose accent dot springs in, one choice per group, with arrow-key navigation and no hover state.

Choose instead:

- `MobileCheckbox`: for any number of choices.
- `MobileSegmented`: for a short row of views.
- `MobileListGroup`: rows that can hold a radio in their trailing content.

#### `arcm:IconButton`

[Mobile icon button](https://docs.tkcode.si/components/mobile-icon-button.md): A 44 by 44 icon-only button with plain, tinted, filled and floating variants and a spring press state.

Choose instead:

- `MobileButton`: a button with text.
- `MobileNavbar`: where plain icon buttons go in the bar.
- `MobileSheet`: for more actions than one floating button can hold.

#### `arcm:Segmented`

[Mobile segmented control](https://docs.tkcode.si/components/mobile-segmented.md): A short row of segments that share the width, one selected, for switching between views of the same content.

Choose instead:

- `MobileTabbar`: for top-level areas.
- `MobileNavbar`: the segmented control often sits under it.
- `MobilePage`: the screen it lives on.

#### `arcm:Picker`

[Mobile picker](https://docs.tkcode.si/components/mobile-picker.md): A list row that shows the current value at its end and opens an action sheet of choices with the current one checked.

Choose instead:

- `MobileActionSheet`: the sheet the picker opens, and its `IsChecked` rows.
- `MobileListGroup`: the group the picker sits in.
- `MobileRadioCards`: for a choice that reads better as pictures.
- `MobileSegmented`: for two to four choices that stay visible.

#### `arcm:RadioCards`

[Mobile radio cards](https://docs.tkcode.si/components/mobile-radio-cards.md): A grid of selectable cards for a choice that reads better as pictures or short descriptions, with a press state and no hover state.

Choose instead:

- `MobileRadio`: one choice as a list of rows.
- `MobileSegmented`: two to four short options in one row.
- `MobilePicker`: a row that shows the value and opens the choices in a sheet.
- `MobileListGroup`: put the grid in a `ListCell` to place it among rows.

## Blocks

### Analytics

#### `MetricsDashboard`

[Metrics dashboard](https://docs.tkcode.si/blocks/metrics-dashboard.md): A one-screen analytics overview with a range switch, metric tabs that count to their totals, an inspectable area chart that can overlay the previous period, and two ranked lists.

Choose instead:

- `KPI drilldown`, `Metric explorer` and `Revenue explorer`, the other Analytics blocks with metric cards and charts.
- `Small multiples` for many series at a glance.
- `SegmentedControl` for a standalone range switch.

#### `KpiDrilldown`

[KPI drilldown](https://docs.tkcode.si/blocks/kpi-drilldown.md): KPI cards with sparklines and period changes that grow in place into a detail view with a trend chart, a prior-period comparison, a readout you can drive by keyboard and a breakdown by dimension.

Choose instead:

- `SegmentedControl` for the switches in other blocks.
- `Metric explorer` and `Revenue explorer`, the other Analytics blocks that go deeper into one number.
- `Metrics dashboard` for a row of KPIs without drilldown.

#### `MetricExplorer`

[Metric explorer](https://docs.tkcode.si/blocks/metric-explorer.md): A row of KPI cards that each open into a chart you can inspect by dragging: the card's surface grows into the panel, the tabs morph the line from metric to metric point by point, the range switch moves a camera window over the daily data, and this period is drawn against the one before it.

Choose instead:

- `Metrics dashboard`, `KPI drilldown` and `Revenue explorer`, the other Analytics blocks around KPIs.
- `SegmentedControl`, the range switch the block uses.
- `Cohort retention`, another block that morphs between views of one dataset.

#### `RevenueExplorer`

[Revenue explorer](https://docs.tkcode.si/blocks/revenue-explorer.md): Monthly recurring revenue as stacked new, expansion and churn layers with three headline numbers and an overview strip: drag its window or handles and the paths, axes and numbers slide to the new range, with range presets, series chips, a previous-period comparison and a crosshair readout for the pointer and the keyboard.

Choose instead:

- `Metrics dashboard`, `KPI drilldown` and `Metric explorer`, the other Analytics blocks.
- `MRR waterfall`, the bridge from opening to closing MRR.
- `SegmentedControl`, the public range switch the presets are modelled on.

#### `MrrWaterfall`

[MRR waterfall](https://docs.tkcode.si/blocks/mrr-waterfall.md): A recurring-revenue bridge from the start of a period to its end: floating bars for new business, expansion, reactivation, contraction and churn, a side panel that lists the accounts behind any bar, and period and unit switches that move every bar, tick and number on one spring.

Choose instead:

- `Metrics dashboard`, `Cohort retention` and the other Analytics blocks.
- `SegmentedControl`, the switches the block uses.

#### `CohortRetention`

[Cohort retention](https://docs.tkcode.si/blocks/cohort-retention.md): How many of each starting group stayed, month by month: a heatmap triangle that morphs into retention curves, headline numbers that compare the newest cohorts with the oldest, segments that repaint every cell, and a cell cursor for the pointer and the keyboard.

Choose instead:

- `Metrics dashboard`, `KPI drilldown` and `Journey flow`, the other Analytics blocks.
- `SegmentedControl`, the switches the block uses.
- `Activity terrain`, another heat map that morphs between two views.

#### `UsageForecast`

[Usage forecast](https://docs.tkcode.si/blocks/usage-forecast.md): A billing cycle against a budget: measured usage and a dashed forecast with its likely range, a budget line you drag or step with the keys while the headline, tiles, red overage and alert chips react, and a metric switch that morphs every path.

Choose instead:

- `Metrics dashboard`, `KPI drilldown`, `Cohort retention`, the other Analytics blocks.
- `SegmentedControl`, the switch the block uses.

#### `JourneyFlow`

[Journey flow](https://docs.tkcode.si/blocks/journey-flow.md): A journey as a Sankey chart: point at a step or a flow to trace that cohort through every stage, select a step to see where its people came from and went next, and switch segments to watch every flow morph.

Choose instead:

- `Cohort retention` and `Metrics dashboard`, the other Analytics blocks.
- `SegmentedControl` for a standalone switch.
- `Sortable data table` when the numbers matter more than the shape.

#### `UptimeStatus`

[Uptime status](https://docs.tkcode.si/blocks/uptime-status.md): A status page for a set of services: 90 days of daily bars with uptime figures and a hover card per day, a response-time chart with p50 and p95 curves against a target for the chosen service, and an incident timeline, all derived from the services' samples and the incidents, with keyboard paging by a week.

Choose instead:

- `Metrics dashboard`, `KPI drilldown` and `Metric explorer`, the other Analytics blocks.
- `Badge` and `Avatar`, the small parts the status badges and the response lead are in the spirit of.
- `Release readiness`, a Projects block with a similar state-changing header.

#### `ChoroplethExplorer`

[Choropleth explorer](https://docs.tkcode.si/blocks/choropleth-explorer.md): A map shaded by a metric in quantile steps with a linked ranked list; choose a region to fly into it and rank its counties, switch the metric to sweep new colours across the map, or change the country.

Choose instead:

- `SegmentedControl` and `MorphSelect`, the switches in the header.
- `Metric explorer` and `Revenue explorer`, the other Analytics blocks that break a number down.
- `Revenue globe` for a 3D view of revenue by location.

#### `ConnectedScatter`

[Connected scatter](https://docs.tkcode.si/blocks/connected-scatter.md): Two measures that move together, drawn as one path: a head point you scrub or play along the months, readouts that count with it, a target line that tints the healthy side, and a switch that morphs the whole path from one series to another.

Choose instead:

- `Metrics dashboard`, `KPI drilldown` and `Revenue explorer`, the other Analytics blocks.
- `SegmentedControl`, the switch the block uses.
- `Line replay`, another block that plays a series through time.

#### `HorizonChart`

[Horizon chart](https://docs.tkcode.si/blocks/horizon-chart.md): Many daily series compared by how far each strays from its own baseline, folded into one thin band row each: the band count folds and unfolds every row on one spring, rows re-sort by name, peak or latest value, and one crosshair reads the same day across every row for the pointer, touch and the keyboard.

Choose instead:

- `Metric explorer` and `Revenue explorer`, the other Analytics blocks with a crosshair across a time axis.
- `Cohort retention`, which also compares many rows over time with a colour scale.
- `SegmentedControl`, the switches the block uses.

#### `CallInsights`

[Call insights](https://docs.tkcode.si/blocks/call-insights.md): A recorded sales call taken apart: a timeline with the sentiment curve, a lane per speaker, key moments and topics under a playhead you play, drag or step; a transcript that follows it; the talk-time split and the next steps.

Choose instead:

- `LineChart` and `Sparkline` for plain time series.
- `Timeline` and `ChatThread` for activity and messages.
- `Account health` and `Lead scoring`, the other sales blocks.

#### `AccountHealth`

[Account health](https://docs.tkcode.si/blocks/account-health.md): One customer account's health: the score with its band and weekly trend, the renewal date and days left, open tickets, usage by metric, the risks, and recommended actions that project the score they win back.

Choose instead:

- `LineChart`, `Badge` and `Checkbox`, the controls the block is made of.
- `Metrics dashboard` and `KPI drilldown` for product-wide numbers.
- `Call insights` and `Lead scoring`.

#### `PivotBuilder`

[Pivot builder](https://docs.tkcode.si/blocks/pivot-builder.md): Build a pivot table by dragging fields into rows, columns and values, or with each chip's keyboard menu; pick each value's aggregation and the table regroups at once with row, column and grand totals.

Choose instead:

- `Table`, the grid the block fills.
- `DataGrid` for editable spreadsheets.
- `Metric explorer` and `Revenue explorer`.

### Finance

#### `MarketTerminal`

[Market terminal](https://docs.tkcode.si/blocks/market-terminal.md): A trading screen with a candlestick chart you zoom and pan, a live watchlist with sparklines and flashing prices, and a market and limit order ticket with its order list.

Choose instead:

- `Budget variance`, the other Finance block.
- `SegmentedControl`, `NumberField`, `AnimatedCounter` and `Button`, the controls the block is made of.
- `Sparkline` and `LineChart` for charts without candles.

#### `BudgetVariance`

[Budget variance](https://docs.tkcode.si/blocks/budget-variance.md): Budget against actual spend by department as bullet charts on one shared scale, with signed variances, a period switch that springs every bar, budget lines that open in place and a total row.

Choose instead:

- `Market terminal`, the other Finance block.
- `SegmentedControl` and `Avatar`, the controls the block is made of.
- `Progress` for a single bar against a goal.

#### `WalletCard`

[Wallet card](https://docs.tkcode.si/blocks/wallet-card.md): A payment card as it sits in a wallet: a drawn card face with an invented network mark, the balance and the month's spending against its limit, recent transactions, a freeze that frosts the card and details that reveal and copy the number.

Choose instead:

- The Credit top-up block for buying usage credits with a saved card.
- The Spend alert block for budgets and alerts on top of card spending.
- `CopyButton`, `Button` and `Badge`, the controls the block uses.

#### `SpendAlert`

[Spend alert](https://docs.tkcode.si/blocks/spend-alert.md): A budget with spending alerts: what was spent against the budget and the period's pace, a meter with a tick for every alert, an editor for the budget and the alerts, and a banner when spending crosses one.

Choose instead:

- The Budget variance block for budgets across departments.
- The Usage forecast block for a budget line over a billing cycle.
- The Wallet card block for the card the spending is on.

#### `InvoiceStudio`

[Invoice studio](https://docs.tkcode.si/blocks/invoice-studio.md): An invoice editor with a live printed preview: a client and payment terms, line items with quantity, price and tax, a discount as a percentage or an amount, totals that follow every edit, and a checked send.

Choose instead:

- The Checkout summary block for an order summary with a pay button.
- `Input`, `NumberField`, `Select` and `Textarea`, the fields the form uses.

### Line charts

#### `SmallMultiples`

[Small multiples](https://docs.tkcode.si/blocks/small-multiples.md): A grid of small line charts, one per group, read as a single picture: one crosshair moves through every panel, the y axes switch between each group's own range and a common one, panels re-sort by value, growth or name, and flat groups can be faded.

Choose instead:

- `LineChart` for a few series on one plot with a gliding crosshair.
- `Sparkline` for a compact trend beside a value.
- `Line replay`, the other Line charts block, for playing one series back in time.

#### `LineReplay`

[Line replay](https://docs.tkcode.si/blocks/line-replay.md): Watch a day of data unfold: the line draws itself as a clock runs, events you mark pop up on the chart when it reaches them, and you can pause, drag to any moment or change the speed.

Choose instead:

- `LineChart` for several series on one plot.
- `Small multiples`, the other Line charts block, for many series side by side.
- `SegmentedControl` and `Button`, which the transport is made of.

### AI

#### `ModelPicker`

[Model picker](https://docs.tkcode.si/blocks/model-picker.md): Choose a model and its reasoning effort from one compact pill: featured models with a note each, an effort setting, every other model by provider, and a summary of what the choice costs.

Choose instead:

- `Select` / `Combobox`: The list is long, searchable or not about models
- `DropdownMenu`: The menu lists actions, not a choice that stays selected
- `SegmentedControl`: A few options must be visible at once
- `Popover`: A small form or panel opens from a button

#### `AiSidePanel`

[AI side panel](https://docs.tkcode.si/blocks/ai-side-panel.md): An assistant beside a page the person reads: it reads the whole page, answers about it or about a selection, and proposes changes as a word diff that the person applies, discards or undoes, with a sweep on the page and an Undo pill.

Choose instead:

- `AiChat`: There is no page to read or change
- `AiComposer`: You only need the box
- `PromptStudio`: The thing being edited is a prompt template

#### `PromptStudio`

[Prompt studio](https://docs.tkcode.si/blocks/prompt-studio.md): A card to edit a prompt template with colored variable chips, try it on saved test cases, and compare and ship versions: version and model menus, variable fields, a Run button and an output panel for the reply.

Choose instead:

- `AiSidePanel`: The thing being edited is a page of content
- `ModelPicker`: Only the model choice is needed
- `TokenTextEditor`: You need your own tokens in a text editor

#### `DocumentExtraction`

[Document extraction](https://docs.tkcode.si/blocks/document-extraction.md): Turns a document into typed data and shows where each value came from: a quiet document viewer beside an editable form whose fields fill in as the model reads, with tinted source text, curved links, low-confidence review and a typed JSON result.

Choose instead:

- `ModelArena`: You compare models, not read a document
- `PromptStudio`: You maintain the prompt
- `AiAnswer`: The result is prose with citations

#### `ModelArena`

[Model arena](https://docs.tkcode.si/blocks/model-arena.md): A blind test of two models: one prompt goes to two anonymous models, both answers stream in at the same pace, and the models are revealed after the vote, with time to first token, speed and cost per answer and a standings list.

Choose instead:

- `AiChat`: One assistant answers
- `PromptStudio`: The thing being compared is a prompt
- `ModelPicker`: Only the model choice is needed

#### `AiAnswer`

[AI answer](https://docs.tkcode.si/blocks/ai-answer.md): A page that answers one question like an article: reasoning, source cards, a streamed answer with headings, lists, a table, code and numbered citations that light the sentence they support, then actions, related questions and a follow-up box.

Choose instead:

- `AiChat`: People go back and forth
- `AiComposer`: You only need the box
- `Markdown`: You only render text
- `ModelPicker`: The model choice lives on a settings page

#### `AiChat`

[AI chat](https://docs.tkcode.si/blocks/ai-chat.md): A chat with an assistant that fills its container: a title menu, a model button and a new chat button on top, a thread with streamed Markdown replies, collapsible reasoning, tool chips, numbered citations and message actions, and a message box at the bottom.

Choose instead:

- `AiComposer`: You need the box, not the whole conversation
- `ChatThread`: The chat is between people
- `ModelPicker`: The model choice lives on a settings page
- `Markdown`: You only render text

#### `AiComposer`

[AI composer](https://docs.tkcode.si/blocks/ai-composer.md): The prompt box of an AI app: a text area that grows, slash commands and @ mentions that become tokens, attachments that upload in place, tool toggles, a model and effort menu, a character counter and a send button that becomes a stop button.

Choose instead:

- `ModelPicker`: The model choice is not tied to writing a prompt
- `TokenTextEditor`: You need the editor, not the whole box
- `MentionInput`: The mentions are people and channels in a comment
- `Textarea`: The text has no commands, files or tools

#### `AgentMemory`

[Agent memory](https://docs.tkcode.si/blocks/agent-memory.md): A card that shows what an assistant remembers: filter by group, search, edit a sentence in place, forget with a few seconds to undo, file a just-noted memory and add one by hand.

Choose instead:

- `Switch`: One setting turns on or off
- `Timeline`: The list is a history in time order
- `Textarea`: People write a longer text
- `Toast`: A short message confirms an action and goes away

#### `AgentOrchestrator`

[Agent orchestrator](https://docs.tkcode.si/blocks/agent-orchestrator.md): A lead agent handing work to sub-agents, shown live: a graph where every task, question and result travels as a dot between the agents, a message log, and a detail panel with each agent's task, current step and result.

Choose instead:

- `AiChat`: One assistant talks with one person
- `ModelArena`: Two models answer the same prompt
- `Timeline`: Events in time order without agents

#### `AgentBuilder`

[Agent builder](https://docs.tkcode.si/blocks/agent-builder.md): Set up an AI agent beside a live test chat: name and description, instructions with a token count, the model, tools with switches, knowledge sources that index in place, a save bar with Discard, and Publish with a status badge.

Choose instead:

- `PromptStudio`: You compare prompt versions on test cases
- `ModelPicker`: Only the model is chosen
- `AiChat`: People talk to the finished agent
- `SettingsPage`: The settings are not about an agent

#### `AgentGallery`

[Agent gallery](https://docs.tkcode.si/blocks/agent-gallery.md): A browsable gallery of ready-made agents: category pills, a search that marks its hits, a sort switch and a responsive grid of cards, each opening a detail view with abilities, the access it needs and prompts to try, where it installs with progress or uninstalls.

Choose instead:

- `ModelPicker`: People switch between a few models
- `SearchResults`: The result list is documents, not things to install
- `PlanComparison`: People compare a handful of plans side by side

#### `McpServers`

[MCP servers](https://docs.tkcode.si/blocks/mcp-servers.md): Manage the tool servers an assistant can call: each server with a live status, its tools behind switches, the error and log when it fails, and a form to add one by URL or by command.

Choose instead:

- `Integrations`: People connect apps from a catalog
- `ApiKeys`: People create and revoke keys
- `Switch`: One setting turns on or off
- `Accordion`: Sections open and close without status or actions

#### `KnowledgeBase`

[Knowledge base](https://docs.tkcode.si/blocks/knowledge-base.md): The documents an assistant can search: add files by picker or drop, watch each one upload, parse and embed with its chunk count, re-index or delete it, and preview which passages a question finds with the matching words marked.

Choose instead:

- `FileUpload`: Files are stored, not indexed for an assistant
- `SearchResults`: People browse search results
- `AgentMemory`: The assistant keeps short facts about a person
- `AiAnswer`: You show an answer with its sources

#### `EvalSuite`

[Eval suite](https://docs.tkcode.si/blocks/eval-suite.md): An evaluation suite for a prompt or a model: test cases run on a baseline and a candidate version, both pass rates with the change in points, every case marked passing, failing, regressed or fixed, filters for the regressions, and an open case with both outputs side by side or as a word diff.

Choose instead:

- `PromptStudio`: One prompt is being written and tried
- `ModelArena`: People vote on two answers without a fixed check
- `Table`: Results are many numeric columns per case

#### `AiInsightCard`

[AI insight card](https://docs.tkcode.si/blocks/ai-insight-card.md): A dashboard card where an assistant explains why a metric moved: the change, the chart with the stretch it means, likely causes you can select, and one suggested next step.

Choose instead:

- `MetricCard` and `LineChart` for numbers and charts without an explanation.
- `AI answer` for a longer, cited answer to one question.
- `Metrics dashboard` and `KPI drilldown`, the Analytics blocks this card sits beside.

#### `AiFeatureLaunch`

[AI feature launch](https://docs.tkcode.si/blocks/ai-feature-launch.md): An in-product announcement of a new AI feature: a short looping demo you can pause, what it does, a try button and a dismiss that remembers why.

Choose instead:

- `AnnouncementBar` for a one-line notice across the page.
- `Card` and `Badge`, the pieces this card is made of.
- `AI setup wizard`, for turning the feature on for a whole workspace.

#### `AiSearchBar`

[AI search bar](https://docs.tkcode.si/blocks/ai-search-bar.md): A search field that answers in plain language above the classic results, with suggested questions, numbered citations, source cards and questions to ask next.

Choose instead:

- `SearchField` and `ExpandingSearch` for search without answers.
- `AI answer` for a long, article-like answer to one question.
- `Search results` for a full results page with filters.

#### `AiSetupWizard`

[AI setup wizard](https://docs.tkcode.si/blocks/ai-setup-wizard.md): A five-step setup that turns on AI for a workspace: provider, model and key, data access, privacy rules, a connection test and a summary before it goes live.

Choose instead:

- `Stepper`, `RadioCards`, `Select`, `PasswordField`, `Checkbox`, `Switch` and `SegmentedControl`, the controls it is made of.
- `Multi-step form`, a general step-by-step form.
- `Model picker` for choosing a model in the product itself.

#### `CatchUp`

[Catch up](https://docs.tkcode.si/blocks/catch-up.md): A while-you-were-away summary: a written recap, highlights, mentions and decisions with who, where and when, a filter by group and read state per item or all at once.

Choose instead:

- `Notification center` for a live feed of updates.
- `Timeline` and `Comment thread` for full histories.
- `AI insight card` for explaining one metric's change.

#### `SmartScheduler`

[Smart scheduler](https://docs.tkcode.si/blocks/smart-scheduler.md): Find a meeting time by saying what matters in plain words: the best slots appear on a week next to everyone's busy times, each with its reasons, ready to book.

Choose instead:

- `Availability picker` for choosing a time by hand across calendars.
- `Week calendar` for a full planner with drag and drop.
- `Textarea`, `Checkbox` and `SegmentedControl`, the controls of its form.

#### `AgentRun`

[Agent run](https://docs.tkcode.si/blocks/agent-run.md): One AI agent run shown live: the goal, a timeline of thinking, tool calls with their input and result, files touched and messages, the clock, cost and tokens, and Stop or Retry.

Choose instead:

- `Agent tasks`, a board of runs, each of which can open this view.
- `Research run` for research agents that read sources and write a report.
- `AI chat` for conversations that call tools.

#### `ResearchRun`

[Research run](https://docs.tkcode.si/blocks/research-run.md): A deep-research run from question to cited report: a stage stepper, the plan, sources filling as they are read, the notes taken from them, and a report whose numbered citations open their sources.

Choose instead:

- `Agent run` for agents that act through tools.
- `AI answer` for a single cited reply.
- `Agent tasks` for many agents at once.

#### `AiInlineEdit`

[AI inline edit](https://docs.tkcode.si/blocks/ai-inline-edit.md): Edit a passage with AI where it stands: select words, say what to change, and review the rewrite inside the paragraph as struck and added words, accepting or rejecting each change.

Choose instead:

- `AI side panel` for suggested changes across a document.
- `AI composer` for writing a new prompt.
- `Prompt studio`, which compares prompt versions word by word.

#### `AgentTasks`

[Agent tasks](https://docs.tkcode.si/blocks/agent-tasks.md): A board of tasks handed to AI agents: Queued, Running, Needs you and Done columns of cards with the owner agent, progress or question, an agent filter, and a press that opens the task's run.

Choose instead:

- `Agent run`, the view a card opens.
- `Agent approvals` for actions waiting for a person.
- `Agent routines` for scheduled agent work.

#### `AgentApprovals`

[Agent approvals](https://docs.tkcode.si/blocks/agent-approvals.md): A queue of actions agents want to take that need a person's yes: each request with the agent's reason, the facts, its risk and an optional note, approved or denied, with an extra check for risky ones.

Choose instead:

- `Agent tasks` for the work the agents are doing.
- `Agent run` for one run in detail.
- `Dialog` for confirming one action in place.

#### `AgentRoutines`

[Agent routines](https://docs.tkcode.si/blocks/agent-routines.md): Scheduled agent routines: cron schedules in plain words with the next run, a strip of recent outcomes, a switch to pause or resume, Run now, and the instructions and run history on demand.

Choose instead:

- `Agent tasks` for one-off work handed to agents.
- `Agent run` for one run in detail.
- `Switch`, the control that pauses a routine.

### App shell

#### `Sidebar`

[Sidebar](https://docs.tkcode.si/blocks/sidebar.md): Workspace navigation with sections, nested pages, counts and a gliding selection marker; collapses to icons.

Choose instead:

- `Tabs`: Two to five views share one object and its header stays in view
- `Breadcrumb` / `Stepper`: The place in a hierarchy or the position in a sequence is the point
- `TreeView`: The pages or files nest more than one level deep
- `CommandPalette`: People search for a page or an action by name rather than browse
- `Drawer`: The window is too narrow for a fixed sidebar and the navigation should slide in
- `UserMenu`: The signed-in person needs a menu of account actions in the header or footer

#### `PageHeader`

[Page header](https://docs.tkcode.si/blocks/page-header.md): A project page header that folds into a compact bar as you scroll, with tabs whose counts roll.

Choose instead:

- `Sidebar`: People move between the sections of the whole app
- `Tabs`: The views sit inside a card or a panel, without a page frame
- `Breadcrumb`: Only the path is needed, with no tabs or actions
- `Dialog`: The title and actions belong to a task that interrupts the page
- `FilterToolbar`: A table or list needs its own filters above the rows
- `DropdownMenu`: A menu of actions appears from a button elsewhere on the page

#### `CommandPalette`

[Command palette](https://docs.tkcode.si/blocks/command-palette.md): A complete keyboard driven action surface with search, grouped results, and shortcuts.

Choose instead:

- `SearchResults`: People search records or documents and need snippets, filters and a results page
- `ExpandingSearch`: A compact search in a header filters the current page or a short list
- `SearchField`: A search box sits inside a page and its results are shown beside it
- `DropdownMenu`: A few actions apply to one object, such as one invoice row
- `Combobox`: The person picks a value that a form saves
- `Select`: The person picks one value from a short fixed list in a form
- `Dialog`: The person must answer a question or fill in a short form before returning to the page

#### `NotificationCenter`

[Notification center](https://docs.tkcode.si/blocks/notification-center.md): A home for updates with read state, grouped information, and animated disclosure.

Choose instead:

- `Toast` / `ToastStack`: A short result must appear once and go away without action
- `Alert`: A problem on the current page must stay visible until it is fixed
- `Popover`: Other content must be anchored to a button, such as a filter form
- `Badge`: A count or a status sits on another control, and no list of updates is needed
- `Timeline`: The events of one record must read in order
- `ChatThread`: People reply to each other in a conversation

#### `EmptyStates`

[Empty states](https://docs.tkcode.si/blocks/empty-states.md): Four empty states in one illustration whose shapes morph between scenes as you switch tabs.

Choose instead:

- `EmptyState`: One list or panel is empty, and one message and one action explain it
- `Skeleton`: The content is loading and its shape is known
- `Alert`: An error or warning concerns content that is still on the page
- `Toast`: A short confirmation follows a save or a send and needs no action
- `Tabs`: The person switches between sections of the page that all have content
- `SearchResults`: A search returns results with snippets and filters, and the empty result is one of its states

#### `SearchResults`

[Search results](https://docs.tkcode.si/blocks/search-results.md): A workspace search page with a suggestions popup, filters whose counts follow the query, a date range, sorting, removable filter chips, highlighted results and a detail sheet.

Choose instead:

- `CommandPalette`: People run commands or jump to a page from anywhere in the app
- `ExpandingSearch`: Search sits in a header or a toolbar and opens on demand
- `SearchField`: The text filters a list that is already on the page
- `FilterToolbar`: Filters sit above a table or a list, as chips, without a search page
- `Tabs`: The kinds are views of one page rather than filters of a query
- `Table`: The results are records to compare by column

#### `DocsSidebar`

[Docs sidebar](https://docs.tkcode.si/blocks/docs-sidebar.md): A documentation sidebar with a version switcher, search that narrows the pages, sections and pages that fold open, and the current page marked and scrolled into view.

Choose instead:

- `Sidebar`, which this block is built on.
- `InboxSidebar` for a mailbox and `SearchResults` for a full search page.
- `Breadcrumb` to show where the current page sits.

#### `InboxSidebar`

[Inbox sidebar](https://docs.tkcode.si/blocks/inbox-sidebar.md): A mail sidebar with Compose, folders with unread counts, colored labels and a storage meter, which collapses to an icon rail.

Choose instead:

- `Sidebar`, which this block is built on, and `DocsSidebar`.
- `NotificationCenter` for a list of alerts and `SelectionToolbar` for bulk actions on selected messages.

#### `SelectionToolbar`

[Selection toolbar](https://docs.tkcode.si/blocks/selection-toolbar.md): A floating bar that rises over a list or table while items are selected, with the count, select all, bulk actions and a way to clear the selection.

Choose instead:

- `FloatingButtonGroup` for a floating tray of tools that does not depend on a selection.
- `Checkbox` for the row selection and `DataGrid` for large tables.
- `InboxSidebar`, whose mail lists often use this bar.

### Auth

#### `Login`

[Login](https://docs.tkcode.si/blocks/login.md): Sign in and sign up pages, from a compact code card to full screen split and immersive layouts.

Choose instead:

- [OTP input](../OtpInput/en-US.md): the code field on its own.
- `LoginCentered`, `LoginSplit`, `LoginImmersive`: password sign in layouts.
- `SignupForm`: account creation.
- `OtpInput`, the code field of the Code view.
- `SignIn` for an embedded email code card.
- `LoginSplit` and `LoginImmersive` for full-screen password and magic link layouts.
- `SignIn` for email-code sign-in in a card.
- `LoginCentered` for passkey-first sign-in on a quiet backdrop.
- `LoginImmersive` for magic-link sign-in over a full-bleed photo.
- `SignupForm` to create an account.
- `OtpInput` for one-time codes.
- `PasswordField` and `Input`, the fields this page is built from.
- `PasswordField` and `PasswordStrength` for the password input on its own.
- `OtpInput` for code-based verification.

#### `OnboardingIllustration`

[Onboarding illustration](https://docs.tkcode.si/blocks/onboarding-illustration.md): A compact first-run card whose line drawing morphs from an empty box to files, a team and a badge as people step through it.

Choose instead:

- `EmptyStates`: A view is empty and the drawing explains why
- `Stepper`: People fill in a form in several steps
- `Dialog`: The card opens on top of the app on first run

#### `OtpInput`

[OTP input](https://docs.tkcode.si/blocks/otp-input.md): A six digit verification flow with paste support and keyboard navigation.

Choose instead:

- `Input` for a single line of text with a label and messages.
- `PasswordField` for secrets people type from memory.
- The Login block, whose email code step uses this field.

#### `MultiStepForm`

[Multi-step form](https://docs.tkcode.si/blocks/multi-step-form.md): A short form asked one step at a time in a card, with a progress list, Back and Continue, checks before each step, and a success state at the end.

Choose instead:

- `Stepper` for a progress indicator on its own.
- `Input`, `Combobox`, `Textarea` and `RadioCards`, the fields used in the examples.
- The other Auth blocks: Login, OTP input and Onboarding illustration.

#### `OnboardingSurvey`

[Onboarding survey](https://docs.tkcode.si/blocks/onboarding-survey.md): A short first-run survey asked one question at a time, with single and multiple choice, a text answer, progress, skipping and a thank-you.

Choose instead:

- `RadioCards`, `Checkbox`, `Textarea` and `Progress`, which the survey is built from.
- `MultiStepForm` for forms in steps and `OnboardingIllustration` for a visual first-run tour.

#### `MagicLinkSignIn`

[Magic link sign-in](https://docs.tkcode.si/blocks/magic-link-sign-in.md): Passwordless sign-in by email link: enter an address, check your inbox with a resend countdown, and send a fresh link when one has expired.

Choose instead:

- `OtpInput` for typed codes, `TwoFactorSetup` for a second step at sign-in.
- `Login`, `LoginCentered` and `LoginImmersive` for full sign-in pages.

### Settings

#### `SettingsPage`

[Settings page](https://docs.tkcode.si/blocks/settings-page.md): A full settings page: section navigation with an account card, the chosen section beside it, and a save bar for unsaved changes.

Choose instead:

- `SettingsGroup` / `SettingsRow`: One list of options is enough, or a section needs its content
- `SettingsCommand`: People search for a setting by name and change it in place
- `Sidebar`: The navigation moves between the areas of the application
- `Tabs`: Views of one object switch without a save step
- `Stepper`: Ordered steps must finish in sequence
- `SecuritySettings` / `BillingOverview`: A section needs a complete security or billing layout

#### `SettingsCommand`

[Settings command](https://docs.tkcode.si/blocks/settings-command.md): Find any setting from one search field and change it in place: toggles flip, choices cycle and links open, all from the keyboard.

Choose instead:

- `SettingsPage`: The settings are split into sections and saved together with a save bar
- `CommandPalette`: People run app commands, not change configured values
- `SearchField`: The text searches records or content, not settings
- `Switch`: A single setting sits in a form or a row that needs no search
- `Select` / `Combobox`: A form needs one value from a long list

#### `SecuritySettings`

[Security settings](https://docs.tkcode.si/blocks/security-settings.md): A security checkup, password change, two-step verification and signed-in sessions, each handled in place.

Choose instead:

- `SettingsPage`: The security card sits inside a page of settings with a navigation list
- `PasswordField` / `PasswordStrength`: You need only a password field, or a password with its rules, outside this page
- `Switch`: A single on or off setting with a label and description
- `ConfirmMorph`: A single destructive action needs a confirmation in place
- `Timeline`: The person needs the history of account events, not the current state

#### `BillingOverview`

[Billing overview](https://docs.tkcode.si/blocks/billing-overview.md): The current plan, next charge, payment method and invoice history on one page, with the actions next to each.

Choose instead:

- `UsageBilling`: The charge depends on metered usage this period, with a spending limit
- `CancelFlow`: The cancellation needs steps, reasons or a retention offer
- `Table`: The payment history is long and must be sorted, filtered or paged
- `SettingsGroup` / `SettingsRow`: You build a settings card that is not a billing summary
- `BillingToggle` / `BillingPrice`: The customer chooses between plans or billing periods
- `Dialog`: A plan change, card update or download needs a confirmation or a form

#### `UsageBilling`

[Usage billing](https://docs.tkcode.si/blocks/usage-billing.md): A metered billing period: spend so far, a projected total, daily spend, overage per meter and a spending limit.

Choose instead:

- `BillingOverview`: The page shows the plan, the payment method and the invoices, with or without usage
- `UsageMeter` / `Progress`: A quota has a limit but no price, such as seats or storage space
- `BarChart` / `LineChart`: The trend over several periods matters more than one period's total
- `MoneyInput`: A single amount is entered on its own, outside the spending limit card
- `Table`: Past invoices or usage lines need sorting and filtering
- `CancelFlow`: An owner wants to end the plan, with its reasons and offer step

#### `CancelFlow`

[Cancel flow](https://docs.tkcode.si/blocks/cancel-flow.md): A considerate cancellation: ask why, offer a fitting alternative, show what ends, hold to confirm, and allow a quick return.

Choose instead:

- `BillingOverview`: The cancel button lives on the billing page, and the flow opens from `CancelPlanRequested`
- `ConfirmMorph`: A small destructive action needs one confirmation in place
- `HoldToConfirm`: A single irreversible action needs a deliberate hold, without reasons or offers
- `RadioCards`: The person chooses between plans or options rather than leaving
- `Dialog`: The flow runs in a modal window, with `Appearance="Plain"`
- `Textarea`: A free-form answer is needed outside a cancellation flow

#### `TwoFactorSetup`

[Two-factor setup](https://docs.tkcode.si/blocks/two-factor-setup.md): Turn on two-factor sign-in: choose an authenticator app or text messages, scan a real QR code, confirm a six-digit code and save backup codes.

Choose instead:

- `OtpInput`, `RadioCards`, `Stepper`, `Checkbox` and `CopyButton`, which the card is built from.
- `SecuritySettings` for the overview page and `MagicLinkSignIn` for passwordless sign-in.

### People

#### `TeamMembers`

[Team members](https://docs.tkcode.si/blocks/team-members.md): The members page of a workspace: invite by typing or pasting addresses that fly into pending invites as the seat count rolls, change roles, search, and remove people with an inline confirm.

Choose instead:

- Invite people, Team directory and Roles and permissions, the other People blocks.
- `Avatar`, `SearchField`, `TextMorph` and `Button`, the controls the block is made of.
- `TagInput` for chips outside an invite flow.

#### `InvitePeople`

[Invite people](https://docs.tkcode.si/blocks/invite-people.md): Invite people by name or email into a workspace, with a role for each, a seat meter against the plan, and avatars that fly from the suggestions into chips and on into a pending list.

Choose instead:

- `Team members`, `Roles and permissions`, `Team directory` and `Profile page`, the other People blocks.
- `TagInput` for plain tags, `Avatar` and `AvatarGroup` for portraits, `UsageMeter` for a standalone meter.

#### `TeamDirectory`

[Team directory](https://docs.tkcode.si/blocks/team-directory.md): A company directory with search, team filters and the picked person's profile beside the list, from bio and status to an email address to copy.

Choose instead:

- `Avatar`: the portraits with initials and the availability dot.
- `SearchField` and `CopyButton`: the standalone search input and copy button.
- `GlidingIndicator`: the highlight that glides between items.

#### `RolesPermissions`

[Roles and permissions](https://docs.tkcode.si/blocks/roles-permissions.md): A matrix of roles and permissions with group checkboxes that ripple, locked owner access, role copies and a review bar that saves every change at once.

Choose instead:

- `Team members`, `Invite people` and `Team directory`, the other People blocks.
- `Settings page` for a page of independent switches with a save bar.
- `Checkbox` and `Switch` for single controls of the same look.
- `DropdownMenu` and `AvatarGroup`, used by the role headers and the header.

#### `ProfilePage`

[Profile page](https://docs.tkcode.si/blocks/profile-page.md): A person's profile as one page: a cover and avatar, an about column with stats, Activity and Projects tabs, and an edit sheet whose saved fields glow once.

Choose instead:

- `SettingsPage` and `SecuritySettings` for account settings.
- `Avatar` and `AvatarGroup` for portraits elsewhere.
- `Tabs` for tabs outside this block.
- `Drawer` for a window-level side panel.

#### `LeadScoring`

[Lead scoring](https://docs.tkcode.si/blocks/lead-scoring.md): Leads ranked by score with stage tabs, a search and score bands; choose a lead to see the fit, engagement and intent factors behind its score, and move one or many leads between stages.

Choose instead:

- `Table`, `SegmentedControl` and `Select`, the controls the block is made of.
- `Kanban board` for stage columns you drag between.
- `Call insights` and `Account health`.

### Developer

#### `ApiKeys`

[API keys](https://docs.tkcode.si/blocks/api-keys.md): API key management where a Create key pill unfolds into a form, the new secret is shown once, rows open into usage details and a hold revokes a key.

Choose instead:

- `HoldToConfirm`, `CopyButton`, `Input`, `SegmentedControl`, `Checkbox`, `Badge` and `Avatar`, the controls the block is made of.
- Webhooks, Integrations and Env variables, the other Developer blocks.

#### `Webhooks`

[Webhooks](https://docs.tkcode.si/blocks/webhooks.md): A webhooks console where you check each endpoint's health and traffic, inspect what was sent and what came back, retry failed deliveries in place and add endpoints with a one-time signing secret.

Choose instead:

- API keys, Integrations and Env variables, the other Developer blocks.
- `Badge`, `Button`, `CopyButton`, `Input`, `Checkbox` and `SegmentedControl`, the controls the block is made of.
- `JsonViewer` for exploring a large JSON document as a tree.

#### `Integrations`

[Integrations](https://docs.tkcode.si/blocks/integrations.md): A directory of apps to connect, with search, counted category filters, a connect pill that spins, connects or offers a retry, and a drawer for permissions, sync frequency and hold to disconnect.

Choose instead:

- `Drawer` for the panel the settings open in.
- `HoldToConfirm` for the disconnect button.
- `SearchField` and `Select` for the search and the frequency menu.
- `EmptyState` for a list that is empty for other reasons.

#### `ImportWizard`

[Import wizard](https://docs.tkcode.si/blocks/import-wizard.md): A four step CSV import in one card: drop a file and preview it, match its columns to your fields with a confidence for each guess, fix or clean up the cells with problems while the counts roll down, then import in batches and read the summary.

Choose instead:

- `FileDropzone`, `Select`, `SegmentedControl`, `Progress`, `AnimatedCounter` and `InlineEdit`, the controls whose patterns the card follows.
- File upload, for attaching files rather than importing their rows.
- API keys, Webhooks, Integrations, Env variables, Domain verify and Webhook tester, the other Developer blocks.

#### `EnvVariables`

[Env variables](https://docs.tkcode.si/blocks/env-variables.md): A project's environment variables as a matrix of switches per environment, with masked values, inline editing, .env import, a fingerprint comparison and a redeploy banner.

Choose instead:

- API keys, Webhooks and Integrations, the other Developer blocks.
- `SearchField`, `SegmentedControl` and `Switch`, used for the toolbar and the compare controls.
- `CopyButton` for copying a single value elsewhere.
- `Alert` for a banner that is not tied to a list of changes.

#### `DomainVerify`

[Domain verify](https://docs.tkcode.si/blocks/domain-verify.md): A custom domain setup card where customers add a domain and copy the DNS records, then a live checker marks each record valid, not found or misconfigured with a one-line fix and finishes with the domain verified and its SSL certificate issued.

Choose instead:

- `CopyButton`, `Button`, `Input` and `TextShimmer`, the controls the card is made of.
- API keys, Webhooks, Integrations, Env variables and Webhook tester, the other Developer blocks.

#### `WebhookTester`

[Webhook tester](https://docs.tkcode.si/blocks/webhook-tester.md): A webhook tester where you pick an event, edit its JSON payload and send a signed test event, watch it go from signed to sent to the endpoint's answer, read the response and retry failed deliveries from a recent list.

Choose instead:

- `Webhooks`, the console for many endpoints, and `ApiKeys`, the other Developer blocks.
- `CopyButton`, `Button`, `Input` and `Select`, the controls the block is made of.

### Pricing

#### `PlanComparison`

[Plan comparison](https://docs.tkcode.si/blocks/plan-comparison.md): Plan cards with a monthly or yearly switch that rolls every price to the new period, a highlighted plan, and a feature matrix that shows what each tier adds.

Choose instead:

- `UsagePricing`: The plan follows from seats and traffic
- `PricingCalculator`: Prices depend on a seat count and roll as it changes
- `SegmentedControl`: You only need the billing toggle
- `CancelFlow`: Someone is downgrading or cancelling

#### `ComparisonTable`

[Comparison table](https://docs.tkcode.si/blocks/comparison-table.md): An us versus them table with a pinned header, a highlighted column and a stacked phone view.

Choose instead:

- The `PlanComparison` block for your own pricing tiers.
- The `PricingCalculator` block for prices that follow a seat count.

#### `PricingCalculator`

[Pricing calculator](https://docs.tkcode.si/blocks/pricing-calculator.md): Plan cards priced by a seat slider and a billing switch: prices roll digit by digit as you drag, and the recommended badge glides to the plan that fits the team.

Choose instead:

- Plan comparison: features of every plan in a table.
- Usage pricing: prices that follow usage instead of seats.
- `BillingToggle` and `BillingPrice`: a period switch and a price that rolls.
- `AnimatedCounter`: a single rolling number.

#### `UsagePricing`

[Usage pricing](https://docs.tkcode.si/blocks/usage-pricing.md): A pricing calculator that picks the plan for you: drag seats and monthly traffic and the plan name morphs, the estimate counts to the new total and the call to action follows.

Choose instead:

- Plan comparison: fixed plans compared feature by feature.
- Pricing calculator: plan cards priced by a seat slider.
- `UsageBilling`: the current period's usage for existing customers.
- `Slider`, `SegmentedControl`, `TextMorph`: the controls the block is built from.

#### `CartDrawer`

[Cart drawer](https://docs.tkcode.si/blocks/cart-drawer.md): A product grid whose items fly into the cart button, a count that rolls, and a side drawer with quantity steppers, a free-shipping progress bar, a rolling subtotal and checkout.

Choose instead:

- `Drawer` for a window-level side panel.
- The Checkout summary block for an order summary with promo codes and a pay button.
- `AnimatedCounter` for a single rolling number.
- `Button`, `Input` and `Progress`, the controls the drawer's parts follow.

#### `CheckoutSummary`

[Checkout summary](https://docs.tkcode.si/blocks/checkout-summary.md): An order summary where an accepted promo code turns into a removable chip, discount and tax lines slide in, totals roll to the new amount and the pay button walks through processing to paid.

Choose instead:

- `CartDrawer` for several items with quantities and a checkout button.
- `BillingOverview` and `UsageBilling` for existing subscriptions.
- `AnimatedCounter` and `RollingDigits` for rolling numbers on their own.

#### `LiveCheckout`

[Live checkout](https://docs.tkcode.si/blocks/checkout-live.md): A subscription checkout whose summary recalculates with every change to plan, billing period, add-ons and details, then moves to the centre and unfolds into a receipt.

Choose instead:

- Checkout summary, for a summary with a promo code next to your own form.
- Plan comparison and Pricing calculator, to choose a plan before the checkout.
- Cart drawer, for physical goods.
- `Input`, `Select` and `Checkbox`, the controls the fields are built from.

#### `SeatManager`

[Seat manager](https://docs.tkcode.si/blocks/seat-manager.md): A team seats card with an avatar row and a seat meter for members, invites and open seats, a stepper that rolls today's prorated charge and the new monthly total, a confirm step before any charge, invites you can resend or revoke with undo, and a full-team state that offers another seat.

Choose instead:

- `Usage billing` and `Billing overview`, the Settings blocks for the rest of a billing page.
- `Credit top-up` and `Checkout summary`, the other Pricing blocks with a confirm step.
- `Avatar group`, `Button` and `Text shimmer`, the pieces the card is built from.

#### `CreditTopUp`

[Credit top-up](https://docs.tkcode.si/blocks/credit-topup.md): A card for buying usage credits: the balance with a two-week usage chart and days left, preset packs with bonus badges, a custom amount slider with a live price, auto top-up with a threshold, the saved payment card, and a new balance that rolls in like an odometer.

Choose instead:

- `Usage billing` and `Billing overview`, the other billing blocks.
- `Slider`, `Switch` and `Button`, the controls the card is built from.
- `Plan comparison` and `Pricing calculator` in the same group.

### Commerce

#### `ProductListing`

[Product listing](https://docs.tkcode.si/blocks/product-listing.md): A product listing page: category chips, a price range, an in-stock switch and a sort over a responsive grid of product cards with ratings, reduced prices, colors and quick add to cart.

Choose instead:

- The Product detail block for one product.
- The Cart drawer block for a cart with checkout.
- `ChipGroup`, `Slider`, `Switch` and `Select`, the filter controls.

#### `ProductDetail`

[Product detail](https://docs.tkcode.si/blocks/product-detail.md): A product page: pictures per color with thumbnails, the price, color swatches, sizes with their stock, a quantity, add to cart and save, and the details and reviews behind a switch.

Choose instead:

- The Product listing block for the catalog page.
- The Cart drawer block for what happens after Add to cart.

#### `DeliveryTracker`

[Delivery tracker](https://docs.tkcode.si/blocks/delivery-tracker.md): Where an order is: the estimated arrival, five status steps from ordered to delivered, a drawn route with the van on it, and the history of scans, newest first.

Choose instead:

- `Stepper` for steps of any process and `Timeline` for any history.
- The Cart drawer and Checkout summary blocks for the steps before the order.

#### `SeatMap`

[Seat map](https://docs.tkcode.si/blocks/seat-map.md): Choose seats on a map of a venue or a cabin: sections colored by price tier, taken seats, a legend with prices, keyboard and pointer picking up to a limit, and a summary with fees and a total.

Choose instead:

- The Seat manager block, which counts team seats in a plan (not places on a map).
- The Checkout summary block for the payment step after Continue.

### Support

#### `SupportConversation`

[Support conversation](https://docs.tkcode.si/blocks/support-conversation.md): A support agent's view of one customer conversation: the messages, a composer for replies or internal notes with saved replies, the status, and a panel with the customer's details and the team's notes.

Choose instead:

- `ChatThread` for the message list on its own.
- `InboxTriage` for the queue of conversations.
- `SupportWidget` for the customer's side.

#### `SupportWidget`

[Support widget](https://docs.tkcode.si/blocks/support-widget.md): The floating help widget a customer opens from the corner of a site: a greeting, article search and recent articles, a chat with the team that shows typing and replies, and the history of earlier conversations.

Choose instead:

- `HelpCenter` for the full help site.
- `ChatThread` for the chat on its own.
- `SupportConversation` for the agent's view.

#### `InboxTriage`

[Inbox triage](https://docs.tkcode.si/blocks/inbox-triage.md): An inbox for getting through it fast: swipe or press a key to archive, snooze, assign or label, undo any step from the bar at the bottom, and watch the count of what is left roll down to inbox zero.

Choose instead:

- `SwipeActions` for the swipeable list on its own.
- `NotificationCenter` for a read-only list of updates.
- `Toast` for a single undoable message.

#### `FeedbackBoard`

[Feedback board](https://docs.tkcode.si/blocks/feedback-board.md): A public board of feature requests: filter by status, sort by top, newest or trending, vote with a rolling count, open a request to discuss it in a comment thread, and suggest new ones.

Choose instead:

- `FeatureVoting` for a compact vote on a short list.
- `CommentThread` for the discussion on its own.
- `HelpCenter` for answers people can read before they ask.

#### `HelpCenter`

[Help center](https://docs.tkcode.si/blocks/help-center.md): A help center home with search, topics and popular articles, and an article view with a breadcrumb, a table of contents that jumps to each section, related articles and a was-this-helpful question.

Choose instead:

- `SupportWidget` for help in the corner of any page.
- `Markdown` for rendering a single article.
- `SearchResults` for a workspace search page with filters.

#### `FeatureVoting`

[Feature voting](https://docs.tkcode.si/blocks/feature-voting.md): A compact card for voting on a short list of proposed features: picking one rolls its count and glides the share bars, and sending the vote turns the card into a thank-you with the results.

Choose instead:

- `FeedbackBoard` for a full board of requests with statuses and comments.
- `Reactions` for a lightweight reaction row under content.

### Media

#### `FileUpload`

[File upload](https://docs.tkcode.si/blocks/file-upload.md): A complete file selection flow with constraints, progress, and error feedback.

Choose instead:

- `FileDropzone` for picking files without upload state.
- `Progress` for showing how much of a single known task is complete.

#### `MediaPlayer`

[Media player](https://docs.tkcode.si/blocks/media-player.md): An audio player with cover art, a playlist, a seek bar, previous and next, and volume with mute; skipping wraps around and keeps playing or paused, and the playing row shows moving bars.

Choose instead:

- File upload, the other Media block.
- `Slider` for a general-purpose range input.
- `Carousel` and `ImageCompare` for browsing pictures.

### Projects

#### `WeekCalendar`

[Week calendar](https://docs.tkcode.si/blocks/week-calendar.md): A week planner where you drag to add, move and resize events and undo the last change, with a month and calendar toggles beside the grid, an all-day row, and three-day or agenda views when narrow.

Choose instead:

- `Calendar` and `DatePicker` for choosing a date.
- `SegmentedControl` for the view switch on its own.
- `Popover` for the Calendars list of narrower calendars.
- `Select`, `DatePicker` and `Input` for the fields of the details popover on their own.
- `Timeline` for a feed of events in time order.

#### `AvailabilityPicker`

[Availability picker](https://docs.tkcode.si/blocks/availability-picker.md): Find a meeting time across several people's calendars, see who is free at each time, and book the one that works.

Choose instead:

- `Calendar` and `DatePicker` for choosing a single date.
- `TimePicker` for typing a time.
- `Button`, which the picker uses to book.
- `GlidingIndicator`, the primitive behind the day highlight.

#### `ProjectBoard`

[Project board](https://docs.tkcode.si/blocks/project-board.md): A compact sprint board: arrow buttons step each card to the next or previous stage and it flies to its new column, under a sprint line, the team and an All work / My work switch.

Choose instead:

- Release readiness, Kanban board, Week calendar and Availability picker, the other Projects blocks, share its people, avatars and progress line.
- `SegmentedControl` for a view switch outside the block.
- `AvatarGroup` for a stack of avatars elsewhere on the page.
- `LayoutMorph` for one set of cards in several layouts.

#### `GanttTimeline`

[Gantt timeline](https://docs.tkcode.si/blocks/gantt-timeline.md): A project timeline of phases and tasks on a calendar: drag bars to move or resize them, dependency arrows that turn red on conflicts, day, week and month zoom, folding phases and undo.

Choose instead:

- Project board for status columns without dates.
- Week calendar for time slots inside days.
- Kanban board for cards that move between columns.

#### `ReleaseReadiness`

[Release readiness](https://docs.tkcode.si/blocks/release-readiness.md): A release gate where a short list of checks unlocks one action, with a progress bar, the owners, a notify switch and the result in place.

Choose instead:

- `Checkbox`, `Switch` and `Button`, the controls the block is made of.
- `Progress` for a standalone progress bar with a label.
- `ActionButton` for a single action with pending and success states but no checks.
- `Project board` and `Kanban board`, the other Projects blocks.

#### `KanbanBoard`

[Kanban board](https://docs.tkcode.si/blocks/kanban-board.md): A team board whose cards lift, tilt with the pointer and spring into the slot that opens for them, with swimlanes by person, live work-in-progress limits, quick add and a details drawer.

Choose instead:

- `ReorderableList` for reordering a single list.
- `ProjectPerson` and the other Projects blocks for the people on the board.
- `SegmentedControl`, `DropdownMenu` and `RollingDigits`, the pieces the board's toolbar, owner menu and counts follow.

#### `GoalTracker`

[Goal tracker](https://docs.tkcode.si/blocks/goal-tracker.md): Team goals and key results for a period: progress bars marked where each result should be by today, owners, confidence, inline check-ins with a value and a note, and a timeline against the line to target.

Choose instead:

- `Progress` and `SegmentedControl`.
- `Release readiness` and `Gantt timeline`, the other Projects blocks.

#### `TaskBreakdown`

[Task breakdown](https://docs.tkcode.si/blocks/task-breakdown.md): Break a large task into subtasks suggested from its description, then edit each title, estimate and assignee, reorder them by dragging or with the keys, and see the total and each person's load before creating them.

Choose instead:

- `ReorderableList`, `NumberField` and `Select`, the controls the block is made of.
- `Kanban board` and `Gantt timeline` for tracking the result.

### Heroes

#### `HeroSection`

[Hero section](https://docs.tkcode.si/blocks/hero-section.md): Three full screen SaaS heroes: a live dashboard rising from the bottom edge over a drifting mesh, a workflow graph that routes sample events node by node, and editorial type over a mesh gradient.

Choose instead:

- `CtaSection`: You ask for a trial or a demo at the end of a page
- `NewsletterSignup`: The action is an email address
- `StatsBand`: You back the claim with numbers just under the hero

#### `HeroSignup`

[Hero signup](https://docs.tkcode.si/blocks/hero-signup.md): A landing hero with a large headline and an email field that validates, sends and confirms in place, over a quiet dot field with a row of faces as proof.

Choose instead:

- `NewsletterSignup` for a signup that shows past issues.
- `CtaSection` for a closing call to action.
- `Input` and `Button`, which the form is built from.

### Features

#### `ScrollStory`

[Scroll story](https://docs.tkcode.si/blocks/scroll-story.md): A story told as the page scrolls: steps of text pass a reading line while a pinned stage beside them changes its picture to the current step.

Choose instead:

- `FeatureBento` and `SpotlightGrid` for features shown together.
- `Stepper` for a process the user moves through in an app.

#### `SpotlightGrid`

[Spotlight grid](https://docs.tkcode.si/blocks/spotlight-grid.md): Feature cards lit by one soft light that follows the pointer or the keyboard focus across the grid, warming the faces and lighting the borders it passes.

Choose instead:

- `FeatureBento` for a grid of cards with live drawings.
- `Card` for a single content card.

#### `FeatureBento`

[Feature bento](https://docs.tkcode.si/blocks/feature-bento.md): A bento grid of features in cards of different sizes, each with a small live drawing that moves only while on screen.

Choose instead:

- `SpotlightGrid` for cards of equal size with an interactive light.
- `ScrollStory` for a scroll-driven walkthrough.

### Social proof

#### `LogoMarquee`

[Logo marquee](https://docs.tkcode.si/blocks/logo-marquee.md): A quiet, continuously moving row of marks with a pause control.

Choose instead:

- `Carousel` for slides people move by hand.
- The `Integrations` block for logos with a description and an action.

#### `StatsBand`

[Stats band](https://docs.tkcode.si/blocks/stats-band.md): Headline numbers that count up in view, each with a tiny visual that proves it and a context line on hover, plain or in a hairline grid.

Choose instead:

- `MetricCard`: One number with context inside a product
- `AnimatedCounter`: One total that changes
- `MetricsDashboard`: Live metrics with charts

#### `TeamShowcase`

[Team showcase](https://docs.tkcode.si/blocks/team-showcase.md): A team section with generated portraits, names and roles, a bio over the portrait on hover, focus or tap, and a department filter that slides the grid into place.

Choose instead:

- `TeamDirectory` for a searchable directory with profiles.
- `StudioPerspectives` for customer quotes.
- `SegmentedControl`, which is the department filter.

#### `StudioPerspectives`

[Studio perspectives](https://docs.tkcode.si/blocks/studio-perspectives.md): A testimonial stage that shows one large quote at a time with the person and their company, moving on by itself with a blur-and-rise change, progress bars, arrows and a pause button.

Choose instead:

- `TeamShowcase` for your own team.
- `Carousel` for a general slide show of any content.
- `HeroSignup` for the section that usually opens the page.

### Content

#### `ChangelogFeed`

[Changelog feed](https://docs.tkcode.si/blocks/changelog-feed.md): Release notes you can filter, open in place and scroll through month by month.

Choose instead:

- `Timeline` for a short vertical list of events.
- `Accordion` for undated expandable content.
- `CopyButton` for the snippets' copy action.

#### `BlogGrid`

[Blog grid](https://docs.tkcode.si/blocks/blog-grid.md): A blog index with a featured post, a category filter, post cards, pagination and an in-place reader.

Choose instead:

- The `ChangelogFeed` block for dated release notes.
- `Pagination` for paging on its own.

#### `ContactSection`

[Contact section](https://docs.tkcode.si/blocks/contact-section.md): A validated contact form that morphs into a confirmation, support channels, and office cards with local times.

Choose instead:

- `FaqSection`: The answer may already be on the page
- `NewsletterSignup`: You only need an email address
- `MultiStepForm`: The form has several steps

#### `FaqSection`

[FAQ section](https://docs.tkcode.si/blocks/faq-section.md): FAQs as an accordion, a topic rail, or a searchable list that highlights matches.

Choose instead:

- `Accordion`: Collapsible content that is not a question list
- `SearchField`: Search over something other than an FAQ
- `ContactSection`: The next step is writing to you

#### `ActivityFeed`

[Activity feed](https://docs.tkcode.si/blocks/activity-feed.md): What happened in a workspace, grouped by day: who did what with an icon per kind, filter chips and a person picker, and new items that slide in live or wait behind a pill while paused.

Choose instead:

- `Timeline` for the day-grouped list on its own.
- `NotificationCenter` for personal updates with read state.
- `InboxTriage` for items that each need a decision.

### Headers and footers

#### `SiteHeader`

[Site header](https://docs.tkcode.si/blocks/site-header.md): A sticky website header that turns solid on scroll, with a gliding active link, mega menu panels, and a mobile sheet.

Choose instead:

- `PageHeader` for the title block of an application page.
- `Sidebar` for navigation inside an application.
- The site footer for the matching bottom of a marketing page.

#### `SiteFooter`

[Site footer](https://docs.tkcode.si/blocks/site-footer.md): A website footer with link columns and newsletter, a minimal layout, and a large fading Arc mark.

Choose instead:

- The Newsletter signup block for a full-width signup section.
- The CTA section block for a closing call to action above the footer.
- The Site header block for the matching top bar.

#### `CtaSection`

[CTA section](https://docs.tkcode.si/blocks/cta-section.md): A call to action as a centered closing section, a split beside a setup card that completes itself, or a dismissible banner.

Choose instead:

- `Button`: You need one action and no section around it

#### `NewsletterSignup`

[Newsletter signup](https://docs.tkcode.si/blocks/newsletter-signup.md): An email signup framed by a stack of past issues; subscribing drops the next issue, addressed to you, onto the front.

Choose instead:

- The site footer block for a one-line newsletter field inside a footer.
- The CTA section block for a call to action that leads to a signup page.
- `EmptyStates` for an empty view with a retryable action.

### Showpieces

Decorative: effects and showpieces. Use one only when the brief asks for that effect, not for ordinary controls.

#### `ActivityTerrain`

[Activity terrain](https://docs.tkcode.si/blocks/activity-terrain.md): A week of hourly activity as a 3D terrain: orbit and zoom it, hover an hour for its numbers, fly to a bar, press it flat into a heat map, and read the total, the peak hours and the busiest day beside it.

Choose instead:

- `ActivityHeatmap`: a year of days as a calendar heat map.
- `BarChart`: values per category with exact comparison.
- `MetricCard`: one number with its change, for dashboards with many measures.

#### `RevenueGlobe`

[Revenue globe](https://docs.tkcode.si/blocks/revenue-globe.md): A live payments map: arcs fly from every city to headquarters on a dotted globe, with a day timeline to replay or scrub and the revenue, regions and top cities beside it.

Choose instead:

- **Metric card** and **Animated counter**: one figure that counts toward its value, without the map.
- **Data grid** and the **line charts**: the precise numbers behind the picture, by hour, city or product.
- **Activity terrain** and **Customer galaxy**: the other showpieces that turn a dataset into a scene to explore.

#### `CustomerGalaxy`

[Customer galaxy](https://docs.tkcode.si/blocks/customer-galaxy.md): Every customer as a dot sized by revenue and colored by health, turning as a galaxy; group them into clusters, fly in, and read the totals.

Choose instead:

- `Treemap`: You want exact areas for parts of a whole, without the packing gaps
- `BarChart`: A handful of categories are compared by one value
- `DataGrid`: People need to read, sort and edit the accounts themselves
- `MetricCard`: A dashboard tile shows one number and its change
- `ActivityHeatmap`: Activity over days and hours matters more than who the customers are

#### `SemanticZoom`

[Semantic zoom](https://docs.tkcode.si/blocks/semantic-zoom.md): An organization map you zoom through from teams to projects to a single task, each level showing new detail, with breadcrumbs, a minimap, a guided tour and the numbers of whatever is in view.

Choose instead:

- `TreeView`: People expand and collapse a deep hierarchy to find one item
- `CustomerGalaxy`: Thousands of items are grouped by an attribute, not nested
- `DataGrid`: People need to read, sort and edit the projects themselves
- `MetricCard`: A dashboard tile shows one number and its change

#### `LayoutMorph`

[Layout morph](https://docs.tkcode.si/blocks/layout-morph.md): One set of cards in six views, from a grid and a list to a fanned stack, a 3D ring and a helix, with every card flying to its new place.

Choose instead:

- `Carousel` for a single row of slides with pagination.
- `CardStack` for a swipeable pile of cards.
- `SegmentedControl` for a view switch outside the block.
- `RollingDigits` for the panel's rolling numbers.
- `ExplodedView` and `CustomerGalaxy`, the other 3D showpieces.

#### `ExplodedView`

[Exploded view](https://docs.tkcode.si/blocks/exploded-view.md): A screen that comes apart as you scroll: its layers tip back, separate with labels, take turns in focus with a caption each, and close into one screen again.

Choose instead:

- `Stepper`: People complete a task step by step
- `Carousel`: Several pictures or slides are browsed one at a time
- `Tabs`: Each part of the story is a view of its own, chosen by name
- `ScrollArea`: The content just needs to scroll
