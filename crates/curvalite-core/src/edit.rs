//! The changes a user can make. Each edit changes the saved objects only; the shapes are
//! rebuilt afterwards.

use serde::de::DeserializeOwned;
use serde::{Deserialize, Serialize};
use serde_json::{Map, Value as Json};

use crate::area::Area;
use crate::attached::SolidsEdit;
use crate::curtain_wall::CurtainWallStyle;
use crate::elevation_style::ElevationStyle;
use crate::furniture::{FurnitureKind, FurnitureStyle};
use crate::guide_edit::GuideEdit;
use crate::hole_edit::HoleEdit;
use crate::hosting::DoorSide;
use crate::level_view::Band;
use crate::levels::LevelList;
use crate::model::{DoorKind, DoorSettings, End, Horizontal, Id, WallSettings};
use crate::own_profile::OwnProfile;
use crate::plan::Point;
use crate::profile::{MemberKind, ProfileStyle};
use crate::railing::RailingStyle;
use crate::saved::Saved;
use crate::section::SectionSettings;
use crate::section_style::SectionStyle;
use crate::slab::{Outline, SlabSettings};
use crate::space::{Around, SpacePlace, SpaceStyle};
use crate::stair::StairStyle;
use crate::styles::{SlabStyle, WallStyle};
use crate::table::TableStyle;
use crate::tag::TagStyle;
use crate::window::WindowStyle;
use crate::{Error, Result, Transform};

/// One change to the model.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
#[serde(tag = "do", rename_all = "snake_case", deny_unknown_fields)]
pub enum Edit {
    /// Put back saved objects and take others away, exactly as given: undo and redo. For a
    /// paste or an import, `DrawLast` goes after it.
    Restore(Box<Saved>),
    /// Take styles from a file of styles, the whole of it or the chosen styles. Equal styles are not doubled and a style
    /// with a taken name gets a number. One step.
    ImportStyles {
        /// The text of the file.
        text: String,
        /// Which styles to take.
        #[serde(default)]
        only: crate::style_transfer::Selection,
    },
    /// Make every length of every style this many times larger: the file got another unit and its styles keep their numbers.
    ScaleStyles {
        /// How many times larger.
        factor: f64,
    },
    /// Make a new wall style.
    AddStyle {
        /// The style.
        style: WallStyle,
    },
    /// Give a wall style another name or other layers, and every wall that has it too.
    ChangeStyle {
        /// The name it has.
        name: String,
        /// What it becomes.
        style: WallStyle,
    },
    /// Delete a wall style that no wall has.
    DeleteStyle {
        /// Its name.
        name: String,
    },
    /// Draw a wall.
    AddWall {
        /// Id of the new wall.
        id: Id,
        /// Start of its line.
        start: Point,
        /// End of its line.
        end: Point,
        /// Whether it is refused where a wall is already. A wall exactly on another cannot be seen.
        #[serde(default)]
        refuse_double: bool,
        /// Settings.
        #[serde(default)]
        settings: WallSettings,
    },
    /// Place a door, an opening or a window: in the wall near the point, or standing free. In the
    /// other edits a door can be each of them too.
    AddDoor {
        /// Id of the new door.
        id: Id,
        /// What it is.
        #[serde(default)]
        kind: DoorKind,
        /// The point.
        at: [f64; 3],
        /// The direction of a door that stands free.
        #[serde(default)]
        direction: Option<Point>,
        /// A point on the side it opens to.
        #[serde(default)]
        opens_towards: Option<Point>,
        /// How near a wall's line the point must be, or nothing for automatic.
        #[serde(default)]
        snap: Option<f64>,
        /// The heights that the view shows, or nothing for all. A wall that it hides is not
        /// taken.
        #[serde(default)]
        seen: Option<Vec<Band>>,
        /// Walls that the view hides in another way than by their height.
        #[serde(default)]
        hidden: Vec<Id>,
        /// Settings.
        #[serde(default)]
        settings: DoorSettings,
    },
    /// Place a window by a closed curve with straight sides: the curve gives its shape, its size, its direction
    /// and its height. In a wall near it, it goes into that wall. A level curve gives one that stands free.
    AddDoorFromCurve {
        /// Id of the new window.
        id: Id,
        /// What it is. Only windows for now.
        #[serde(default)]
        kind: DoorKind,
        /// The corners of the curve, in the model.
        corners: Vec<[f64; 3]>,
        /// A point on the side it opens to.
        #[serde(default)]
        opens_towards: Option<Point>,
        /// How near a wall's line the curve must be, or nothing for automatic.
        #[serde(default)]
        snap: Option<f64>,
        /// The heights that the view shows, or nothing for all.
        #[serde(default)]
        seen: Option<Vec<Band>>,
        /// Walls that the view hides in another way than by their height.
        #[serde(default)]
        hidden: Vec<Id>,
        /// Settings.
        #[serde(default)]
        settings: DoorSettings,
    },
    /// Change some settings of walls; the settings that are not named stay.
    ChangeWalls {
        /// The walls.
        ids: Vec<Id>,
        /// The settings to change.
        settings: Map<String, Json>,
    },
    /// Change some settings of doors; the settings that are not named stay.
    ChangeDoors {
        /// The doors.
        ids: Vec<Id>,
        /// The settings to change.
        settings: Map<String, Json>,
    },
    /// Drag a wall's end point: the wall stretches or turns.
    MoveWallEnd {
        /// The wall.
        id: Id,
        /// Which end.
        end: End,
        /// Where to.
        to: Point,
    },
    /// Drag a wall's side arrow: the wall gets longer or shorter without turning.
    StretchWall {
        /// The wall.
        id: Id,
        /// Which end.
        end: End,
        /// The cursor point.
        to: Point,
    },
    /// Drag a wall's top arrow: the height changes.
    MoveWallTop {
        /// The wall.
        id: Id,
        /// The height of the cursor.
        z: f64,
    },
    /// Drag a wall's bottom arrow: the whole wall moves up or down.
    MoveWallBottom {
        /// The wall.
        id: Id,
        /// The height of the cursor.
        z: f64,
    },
    /// Drag a door: it slides along its wall, goes to another wall, or comes loose.
    MoveDoor {
        /// The door.
        id: Id,
        /// The cursor point.
        to: [f64; 3],
        /// Which part of its width is dragged, or nothing for the one at its insertion point.
        #[serde(default)]
        grip: Option<Horizontal>,
        /// How near a wall's line the point must be, or nothing for automatic.
        #[serde(default)]
        snap: Option<f64>,
        /// The heights that the view shows, or nothing for all. A wall that it hides is not
        /// taken.
        #[serde(default)]
        seen: Option<Vec<Band>>,
        /// Walls that the view hides in another way than by their height.
        #[serde(default)]
        hidden: Vec<Id>,
    },
    /// Drag one side of a door's hole. The opposite side stays.
    MoveDoorSide {
        /// The door.
        id: Id,
        /// Which side.
        side: DoorSide,
        /// The cursor point.
        to: [f64; 3],
    },
    /// Turn a door that stands free towards a point.
    TurnDoor {
        /// The door.
        id: Id,
        /// The point.
        towards: Point,
    },
    /// Make a door open to the side of a point.
    OpenDoor {
        /// The door.
        id: Id,
        /// The point.
        towards: Point,
    },
    /// Make a new window style.
    AddWindowStyle {
        /// The style.
        style: WindowStyle,
    },
    /// Give a window style another name or other values, and every window that has it too.
    ChangeWindowStyle {
        /// The name it has.
        name: String,
        /// What it becomes.
        style: WindowStyle,
    },
    /// Delete a window style that no window has.
    DeleteWindowStyle {
        /// Its name.
        name: String,
    },
    /// Make a new slab style.
    AddSlabStyle {
        /// The style.
        style: SlabStyle,
    },
    /// Give a slab style another name or other layers, and every slab that has it too.
    ChangeSlabStyle {
        /// The name it has.
        name: String,
        /// What it becomes.
        style: SlabStyle,
    },
    /// Delete a slab style that no slab has.
    DeleteSlabStyle {
        /// Its name.
        name: String,
    },
    /// Draw a slab.
    AddSlab {
        /// Id of the new slab.
        id: Id,
        /// Its boundary.
        outline: Outline,
        /// Settings.
        #[serde(default)]
        settings: SlabSettings,
    },
    /// Change some settings of slabs; the settings that are not named stay.
    ChangeSlabs {
        /// The slabs.
        ids: Vec<Id>,
        /// The settings to change.
        settings: Map<String, Json>,
    },
    /// Drag a corner of a slab.
    MoveSlabCorner {
        /// The slab.
        id: Id,
        /// 0 for the boundary, and from 1 for its holes.
        ring: usize,
        /// Which corner of it, from 0.
        corner: usize,
        /// Where to.
        to: Point,
    },
    /// Give a layer of slabs its own thickness.
    SetSlabLayer {
        /// The slabs.
        ids: Vec<Id>,
        /// Which layer, from 0 at the top.
        layer: usize,
        /// The thickness, or nothing for that of the style.
        thickness: Option<f64>,
    },
    /// Make slabs larger by these areas. One that does not touch a slab changes nothing.
    AddToSlabs {
        /// The slabs.
        ids: Vec<Id>,
        /// The areas.
        areas: Vec<Area>,
    },
    /// Take these areas away from slabs. One that is cut in two stays one slab, and one that loses
    /// everything is gone.
    SubtractFromSlabs {
        /// The slabs.
        ids: Vec<Id>,
        /// The areas.
        areas: Vec<Area>,
    },
    /// Make a new column or beam style.
    AddProfileStyle {
        /// The style. It says what it is for.
        style: ProfileStyle,
    },
    /// Give a column or beam style another name or other sizes, and everything that has it too.
    ChangeProfileStyle {
        /// The name it has.
        name: String,
        /// What it becomes.
        style: ProfileStyle,
    },
    /// Delete a column or beam style that nothing has.
    DeleteProfileStyle {
        /// What it is for.
        of: MemberKind,
        /// Its name.
        name: String,
    },
    /// Draw a column or a beam.
    AddMember {
        /// Id of the new object.
        id: Id,
        /// What it is.
        kind: MemberKind,
        /// The point of a column, or where the line of a beam starts.
        start: [f64; 3],
        /// Where the line of a beam ends.
        #[serde(default)]
        end: Option<[f64; 3]>,
        /// The settings that are not the starting ones. The elevation is measured from the points.
        #[serde(default)]
        settings: Map<String, Json>,
    },
    /// Change some settings of columns and beams; the settings that are not named stay.
    ChangeMembers {
        /// The columns and beams.
        ids: Vec<Id>,
        /// The settings to change.
        settings: Map<String, Json>,
    },
    /// Give doors and windows values of their own for the inputs of their Grasshopper style. A null takes one back to the style's.
    SetDoorValues {
        /// The doors and windows.
        ids: Vec<Id>,
        /// The input names with their values.
        values: Map<String, Json>,
    },
    /// The size of the box of the shape that Rhino made for a door, window or opening of a Grasshopper style: the size of its hole.
    SetHoleBox {
        /// The door, window or opening.
        id: Id,
        /// Width and height in metres.
        size: [f64; 2],
        /// The corners of the curve chosen as the hole, across and up in metres, when that is what cuts.
        #[serde(default)]
        outline: Option<Vec<[f64; 2]>>,
    },
    /// Say which curtain wall a door or window lies in, or none. Placing and moving a door use this.
    SetDoorCurtain {
        /// The door, window or opening.
        id: Id,
        /// The curtain wall and the distance of the door's point from its start, or `None` for none.
        curtain: Option<crate::door::CurtainHost>,
    },
    /// Give columns values of their own for the inputs of their Grasshopper style. A null takes one back to the style's.
    SetMemberValues {
        /// The columns.
        ids: Vec<Id>,
        /// The input names with their values.
        values: Map<String, Json>,
    },
    /// The same for railings.
    SetRailingValues {
        /// The railings.
        ids: Vec<Id>,
        /// The input names with their values.
        values: Map<String, Json>,
    },
    /// The same for walls.
    SetWallValues {
        /// The walls.
        ids: Vec<Id>,
        /// The input names with their values.
        values: Map<String, Json>,
    },
    /// The same for curtain walls.
    SetCurtainWallValues {
        /// The curtain walls.
        ids: Vec<Id>,
        /// The input names with their values.
        values: Map<String, Json>,
    },
    /// The same for furniture.
    SetFurnitureValues {
        /// The pieces.
        ids: Vec<Id>,
        /// The input names with their values.
        values: Map<String, Json>,
    },
    /// Drag an end of a beam, or a column by its point.
    MoveMemberEnd {
        /// The column or beam.
        id: Id,
        /// Which end.
        end: End,
        /// Where to.
        to: [f64; 3],
    },
    /// Drag the arrow at an end of a beam or at the top of a column: it only gets longer or shorter.
    StretchMember {
        /// The column or beam.
        id: Id,
        /// Which end. The top of a column is its end.
        end: End,
        /// The cursor point.
        to: [f64; 3],
    },
    /// Make a new stair style.
    AddStairStyle {
        /// The style.
        style: StairStyle,
    },
    /// Give a stair style another name or other values, and every stair that has it too.
    ChangeStairStyle {
        /// The name it has.
        name: String,
        /// What it becomes.
        style: StairStyle,
    },
    /// Delete a stair style that no stair has.
    DeleteStairStyle {
        /// Its name.
        name: String,
    },
    /// Draw a stair.
    AddStair {
        /// Id of the new stair.
        id: Id,
        /// The point at its foot.
        start: [f64; 3],
        /// The points that the user clicked after it. Each one stops a flight.
        #[serde(default)]
        turns: Vec<Point>,
        /// The cursor: where the last flight goes to. Without it, the stair goes straight on.
        #[serde(default)]
        towards: Option<Point>,
        /// The levels, to know how far up the next one is.
        #[serde(default)]
        levels: Option<LevelList>,
        /// The settings that are not the starting ones. The elevation is measured from the start,
        /// and without a height it goes up to the next level.
        #[serde(default)]
        settings: Map<String, Json>,
    },
    /// Change some settings of stairs; the settings that are not named stay.
    ChangeStairs {
        /// The stairs.
        ids: Vec<Id>,
        /// The settings to change.
        settings: Map<String, Json>,
    },
    /// Drag a point of a stair: its flight turns, and nothing gets longer.
    MoveStairPoint {
        /// The stair.
        id: Id,
        /// Which point: 0 at the foot, then each turn, then the end.
        point: usize,
        /// The cursor point.
        to: Point,
    },
    /// Cut the hole in a slab that a stair needs.
    SubtractStair {
        /// The slab.
        id: Id,
        /// The stair.
        stair: Id,
        /// The height to keep free above each step.
        free_height: f64,
    },
    /// Make a new railing style.
    AddRailingStyle {
        /// The style.
        style: RailingStyle,
    },
    /// Give a railing style another name or other values, and every railing that has it too.
    ChangeRailingStyle {
        /// The name it has.
        name: String,
        /// What it becomes.
        style: RailingStyle,
    },
    /// Delete a railing style that no railing has.
    DeleteRailingStyle {
        /// Its name.
        name: String,
    },
    /// Draw a railing.
    AddRailing {
        /// Id of the new railing.
        id: Id,
        /// The points of its path. A point that comes twice counts once.
        points: Vec<[f64; 3]>,
        /// The settings that are not the starting ones. The elevation is measured from the points.
        #[serde(default)]
        settings: Map<String, Json>,
    },
    /// Change some settings of railings; the settings that are not named stay.
    ChangeRailings {
        /// The railings.
        ids: Vec<Id>,
        /// The settings to change.
        settings: Map<String, Json>,
    },
    /// Drag a point of the path of a railing, also up or down.
    MoveRailingPoint {
        /// The railing.
        id: Id,
        /// Which point, from 0.
        point: usize,
        /// Where to.
        to: [f64; 3],
    },
    /// Make a new curtain wall style.
    AddCurtainWallStyle {
        /// The style.
        style: CurtainWallStyle,
    },
    /// Give a curtain wall style another name or other values, and every curtain wall that has it
    /// too.
    ChangeCurtainWallStyle {
        /// The name it has.
        name: String,
        /// What it becomes.
        style: CurtainWallStyle,
    },
    /// Delete a curtain wall style that no curtain wall has.
    DeleteCurtainWallStyle {
        /// Its name.
        name: String,
    },
    /// Draw a curtain wall.
    AddCurtainWall {
        /// Id of the new curtain wall.
        id: Id,
        /// Start of its line.
        start: Point,
        /// End of its line.
        end: Point,
        /// The settings that are not the starting ones.
        #[serde(default)]
        settings: Map<String, Json>,
    },
    /// Change some settings of curtain walls; the settings that are not named stay.
    ChangeCurtainWalls {
        /// The curtain walls.
        ids: Vec<Id>,
        /// The settings to change.
        settings: Map<String, Json>,
    },
    /// Drag an end point of a curtain wall: it stretches or turns.
    MoveCurtainWallEnd {
        /// The curtain wall.
        id: Id,
        /// Which end.
        end: End,
        /// Where to.
        to: Point,
    },
    /// Drag a side arrow of a curtain wall: it gets longer or shorter without turning.
    StretchCurtainWall {
        /// The curtain wall.
        id: Id,
        /// Which end.
        end: End,
        /// The cursor point.
        to: Point,
    },
    /// Drag the top arrow of a curtain wall: the height changes.
    MoveCurtainWallTop {
        /// The curtain wall.
        id: Id,
        /// The height of the cursor.
        z: f64,
    },
    /// Drag the bottom arrow of a curtain wall: it moves up or down.
    MoveCurtainWallBottom {
        /// The curtain wall.
        id: Id,
        /// The height of the cursor.
        z: f64,
    },
    /// Give the panels of some cells of one curtain wall a material, or take it away again.
    SetCurtainWallCells {
        /// The curtain wall.
        id: Id,
        /// Column and row of each cell, from 0. Empty is all cells that have a material of their own.
        #[serde(default)]
        cells: Vec<[u32; 2]>,
        /// The material by its OPO key. None gives the cells the material of the style again.
        #[serde(default)]
        material: Option<String>,
    },
    /// Leave cells of one curtain wall open, give them a grid of their own, or one panel again.
    SetCurtainWallCellShapes {
        /// The curtain wall.
        id: Id,
        /// Column and row of each cell, from 0. Empty is all cells that have a shape of their own.
        #[serde(default)]
        cells: Vec<[u32; 2]>,
        /// No panel.
        #[serde(default)]
        empty: bool,
        /// Panes across and up. Without it and not empty, the cell is one panel again.
        #[serde(default)]
        grid: Option<[u32; 2]>,
    },
    /// Make a new space style.
    AddSpaceStyle {
        /// The style.
        style: SpaceStyle,
    },
    /// Give a space style another name or other values, and every space that has it too.
    ChangeSpaceStyle {
        /// The name it has.
        name: String,
        /// What it becomes.
        style: SpaceStyle,
    },
    /// Delete a space style that no space has.
    DeleteSpaceStyle {
        /// Its name.
        name: String,
    },
    /// Make a space.
    AddSpace {
        /// Id of the new space.
        id: Id,
        /// The room or the outline that it fills.
        place: SpacePlace,
        /// The height where it is drawn. The elevation of its settings is measured from here.
        z: f64,
        /// What the caller knows about the surroundings.
        #[serde(default)]
        around: Around,
        /// The settings that are not the starting ones. Without a height it goes up to the next
        /// level.
        #[serde(default)]
        settings: Map<String, Json>,
    },
    /// Change some settings of spaces; the settings that are not named stay.
    ChangeSpaces {
        /// The spaces.
        ids: Vec<Id>,
        /// The settings to change. Without a height, it goes up to the next level again.
        settings: Map<String, Json>,
        /// What the caller knows about the surroundings.
        #[serde(default)]
        around: Around,
    },
    /// Drag the point of a space: it fills the room where that is now. Its label goes along.
    MoveSpacePoint {
        /// The space.
        id: Id,
        /// Where to.
        to: Point,
        /// What the caller knows about the surroundings.
        #[serde(default)]
        around: Around,
    },
    /// Drag the label of a space.
    MoveSpaceLabel {
        /// The space.
        id: Id,
        /// Where to.
        to: Point,
    },
    /// Drag a corner of an outline that the user gave.
    MoveSpaceCorner {
        /// The space.
        id: Id,
        /// 0 for its boundary and then 1 and up for its holes.
        ring: usize,
        /// Which corner of that.
        corner: usize,
        /// Where to.
        to: Point,
    },
    /// Give a space another room or another outline. Everything else about it stays.
    SetSpaceOutline {
        /// The space.
        id: Id,
        /// The room or the outline.
        place: SpacePlace,
        /// What the caller knows about the surroundings.
        #[serde(default)]
        around: Around,
    },
    /// Find the rooms of spaces again, after what stands around them changed. A space with an
    /// outline of its own stays as it is.
    UpdateSpaces {
        /// The spaces.
        ids: Vec<Id>,
        /// What the caller knows about the surroundings.
        #[serde(default)]
        around: Around,
    },
    /// Make a new tag style.
    AddTagStyle {
        /// The style.
        style: TagStyle,
    },
    /// Give a tag style another name or other values, and every tag that has it too.
    ChangeTagStyle {
        /// The name it has.
        name: String,
        /// What it becomes.
        style: TagStyle,
    },
    /// Delete a tag style that no tag has.
    DeleteTagStyle {
        /// Its name.
        name: String,
    },
    /// Make a new table style.
    AddTableStyle {
        /// The style.
        style: TableStyle,
    },
    /// Give a table style another name or other values. Tables that have it follow.
    ChangeTableStyle {
        /// The name it has.
        name: String,
        /// What it becomes.
        style: TableStyle,
    },
    /// Delete a table style that no table has.
    DeleteTableStyle {
        /// Its name.
        name: String,
    },
    /// Add a style of opening elevations.
    AddOpeningElevationStyle {
        /// The style.
        style: ElevationStyle,
    },
    /// Give a style of opening elevations another name or other values.
    ChangeOpeningElevationStyle {
        /// The name it has.
        name: String,
        /// What it becomes.
        style: ElevationStyle,
    },
    /// Delete a style of opening elevations. The first one stays.
    DeleteOpeningElevationStyle {
        /// Its name.
        name: String,
    },
    /// Make a new table.
    AddTable {
        /// Its id.
        id: Id,
        /// The settings that are not the starting ones.
        #[serde(default)]
        settings: Map<String, Json>,
    },
    /// Change some settings of tables; the settings that are not named stay.
    ChangeTables {
        /// The tables.
        ids: Vec<Id>,
        /// The settings to change.
        settings: Map<String, Json>,
    },
    /// Take tables away.
    DeleteTables {
        /// The tables.
        ids: Vec<Id>,
    },
    /// Give an object a tag.
    AddTag {
        /// Id of the new tag.
        id: Id,
        /// The object.
        element: Id,
        /// Where it goes, or nothing for beside the object.
        #[serde(default)]
        at: Option<Point>,
        /// The levels, to let it lie on the floor where its object is.
        #[serde(default)]
        levels: Option<LevelList>,
        /// The settings that are not the starting ones.
        #[serde(default)]
        settings: Map<String, Json>,
    },
    /// Change some settings of tags; the settings that are not named stay.
    ChangeTags {
        /// The tags.
        ids: Vec<Id>,
        /// The settings to change. `position` is the place itself.
        settings: Map<String, Json>,
    },
    /// Draw a section line.
    AddSection {
        /// Id of the new section line.
        id: Id,
        /// Start of the line.
        start: Point,
        /// End of the line.
        end: Point,
        /// A point on the side to look to, as far from the line as you see. Without it, it looks
        /// to the left as far as the settings say.
        #[serde(default)]
        towards: Option<Point>,
        /// Settings. Without a reference it gets the next free one.
        #[serde(default)]
        settings: SectionSettings,
        /// The points between start and end.
        #[serde(default)]
        jogs: Vec<Point>,
        /// Its style. Without one it gets the first style that every file starts with.
        #[serde(default)]
        style: Option<SectionStyle>,
    },
    /// Add a jog to a section line, at the place of the line nearest to a point.
    AddSectionJog {
        /// The section line.
        id: Id,
        /// Where the user clicked.
        near: Point,
    },
    /// Take away the jog of a section line that is nearest to a point.
    RemoveSectionJog {
        /// The section line.
        id: Id,
        /// Where the user clicked.
        near: Point,
    },
    /// Drag a jog.
    MoveSectionJog {
        /// The section line.
        id: Id,
        /// Which jog, from the start.
        index: usize,
        /// Where to.
        to: Point,
    },
    /// Drag the text at an end of a section line.
    MoveSectionText {
        /// The section line.
        id: Id,
        /// Which end.
        end: End,
        /// Where to.
        to: Point,
    },
    /// Give section lines a style.
    SetSectionStyle {
        /// The section lines.
        ids: Vec<Id>,
        /// The whole style.
        style: SectionStyle,
    },
    /// Change some settings of section lines; the settings that are not named stay.
    ChangeSections {
        /// The section lines.
        ids: Vec<Id>,
        /// The settings to change.
        settings: Map<String, Json>,
    },
    /// Drag an end of a section line.
    MoveSectionEnd {
        /// The section line.
        id: Id,
        /// Which end.
        end: End,
        /// Where to.
        to: Point,
    },
    /// Drag the depth of a section line. On the other side of the line, it looks to that side.
    MoveSectionDepth {
        /// The section line.
        id: Id,
        /// The cursor point.
        to: Point,
    },
    /// Turn the viewing direction of section lines around.
    ReverseSections {
        /// The section lines.
        ids: Vec<Id>,
    },
    /// Give restored section lines and guides that are copies a reference or label of their own:
    /// the next free one.
    RenumberSections {
        /// The copies, in their order. Other objects are passed over.
        ids: Vec<Id>,
    },
    /// Move, rotate, mirror or scale objects.
    Transform {
        /// The objects.
        ids: Vec<Id>,
        /// How.
        by: Transform,
    },
    /// The file got another unit and kept its numbers, so everything about these objects is this
    /// many times larger: also what comes from their style.
    ChangeUnit {
        /// The objects.
        ids: Vec<Id>,
        /// The factor.
        factor: f64,
    },
    /// The levels of the file changed: the walls, doors and openings on them go along.
    FollowLevels {
        /// The levels as they were.
        before: LevelList,
        /// The levels now.
        after: LevelList,
    },
    /// Copy objects and transform the copies.
    Copy {
        /// Pairs of the id of an object and the id of its copy.
        ids: Vec<(Id, Id)>,
        /// How.
        by: Transform,
    },
    /// Make restored walls later than all others: they are copies, or came from another file
    /// with a drawing order of its own. Among themselves they keep their order.
    DrawLast {
        /// Pairs of the id of an original and the id of its copy. Doors are passed over.
        ids: Vec<(Id, Id)>,
    },
    /// Make a style of furniture, elements or annotations. Its kind is the kind of `style`.
    AddFurnitureStyle {
        /// The style.
        style: FurnitureStyle,
    },
    /// Give a furniture style another name or other values, and every object of its kind that has it too.
    ChangeFurnitureStyle {
        /// The kind of object.
        kind: FurnitureKind,
        /// The name it has.
        name: String,
        /// What it becomes.
        style: FurnitureStyle,
    },
    /// Delete a furniture style that no object of its kind uses.
    DeleteFurnitureStyle {
        /// The kind of object.
        kind: FurnitureKind,
        /// Its name.
        name: String,
    },
    /// Make an own profile, from the outline of a flat closed curve.
    AddOwnProfileStyle {
        /// The profile.
        style: OwnProfile,
    },
    /// Give an own profile another name or outline, and the column and beam styles and objects that use it too.
    ChangeOwnProfileStyle {
        /// The name it has.
        name: String,
        /// What it becomes.
        style: OwnProfile,
    },
    /// Delete an own profile that no column or beam style or object uses.
    DeleteOwnProfileStyle {
        /// Its name.
        name: String,
    },
    /// Place a furniture, element or annotation.
    AddFurniture {
        /// Id of the new object.
        id: Id,
        /// What kind of object it is.
        kind: FurnitureKind,
        /// Its position.
        point: [f64; 3],
        /// The settings that are not the starting ones.
        #[serde(default)]
        settings: Map<String, Json>,
    },
    /// Change some settings of objects; the settings that are not named stay. `position` moves them.
    ChangeFurniture {
        /// The objects.
        ids: Vec<Id>,
        /// The settings to change.
        settings: Map<String, Json>,
    },
    /// Delete objects. The doors of a deleted wall go with it.
    Delete {
        /// The objects.
        ids: Vec<Id>,
    },
    /// An edit of guides. Its own `do` says which.
    #[serde(untagged)]
    Guide(GuideEdit),
    /// An edit of door and opening styles and arrays of openings.
    #[serde(untagged)]
    Hole(HoleEdit),
    /// An edit of roofs and roof styles. Its own `do` says which.
    #[serde(untagged)]
    Roof(crate::roof_edit::RoofEdit),
    /// An edit of own fields. Its own `do` says which, so it is untagged like guides.
    #[serde(untagged)]
    Field(crate::field_edit::FieldEdit),
    /// An edit tool: flip, split, set path, fillet, extend. Its own `do` says which.
    #[serde(untagged)]
    Tool(crate::edit_tools::ToolEdit),
    /// An edit of the solids that objects carry. Its own `do` says which.
    #[serde(untagged)]
    Solids(SolidsEdit),
}

/// The settings that a record does not show while they are empty.
const OPTIONAL_SETTINGS: [&str; 8] = [
    "slope",
    "joints",
    "lean",
    "top_thickness",
    "bottom_thickness",
    "radius",
    "clockwise",
    "edge_slopes",
];

/// Settings with some values replaced.
pub(crate) fn changed<T: Serialize + DeserializeOwned>(
    old: &T,
    new: &Map<String, Json>,
) -> Result<T> {
    let unusable = |e: serde_json::Error| Error(format!("A setting has an unusable value: {e}."));
    let mut all = serde_json::to_value(old).map_err(unusable)?;
    for (name, value) in new {
        match all.get_mut(name) {
            Some(slot) => *slot = value.clone(),
            // A setting that is left out of the saved record while it is empty.
            None if OPTIONAL_SETTINGS.contains(&name.as_str()) => {
                all[name] = value.clone();
            }
            None => return Err(Error(format!("There is no setting named “{name}”."))),
        }
    }
    serde_json::from_value(all).map_err(unusable)
}
