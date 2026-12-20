//! A section line with jogs: its path, what it draws and what each piece of it sees.

use crate::label::Text;
use crate::model::{End, Side};
use crate::plan::{Point, add, distance, dot, left_of, scale, sub, unit};
use crate::preview::Line;
use crate::section::{ChangedSection, Limit, Section, SectionHandles};
use crate::section_style::end_mark;
use crate::{Error, Result};

/// The shortest piece of a section line.
const SHORTEST: f64 = 0.01;
/// The most jogs.
const MOST_JOGS: usize = 64;

impl Section {
    /// Its points from the start to the end, jogs between.
    pub fn path(&self) -> Vec<Point> {
        let mut path = vec![self.start];
        path.extend(&self.jogs);
        path.push(self.end);
        path
    }

    /// Whether the pieces are long enough and none crosses another.
    pub(crate) fn check_path(&self) -> Result<()> {
        if self.jogs.len() > MOST_JOGS {
            return Err(Error::new("A section line cannot have so many jogs."));
        }
        let path = self.path();
        if path
            .windows(2)
            .any(|p| distance(p[0], p[1]) < SHORTEST * self.scale)
        {
            return Err(Error::new(
                "The section line is too short, or two of its points are at the same place.",
            ));
        }
        let pieces: Vec<[Point; 2]> = path.windows(2).map(|p| [p[0], p[1]]).collect();
        for (i, a) in pieces.iter().enumerate() {
            if pieces
                .get(i + 2..)
                .unwrap_or_default()
                .iter()
                .any(|b| crosses(*a, *b))
            {
                return Err(Error::new(
                    "A section line cannot cross itself. Move the jog so that the pieces do not cross.",
                ));
            }
        }
        Ok(())
    }

    /// A point of the world in the frame of the line: along its first piece and to the left of it.
    fn in_frame(&self, p: Point) -> Point {
        let along = self.direction();
        let from = sub(p, self.start);
        [
            dot(from, along) / self.scale,
            dot(from, left_of(along)) / self.scale,
        ]
    }

    /// 1 when it looks to the left, and -1 to the right.
    fn side(&self) -> f64 {
        if self.looks_to == Side::Left {
            1.0
        } else {
            -1.0
        }
    }

    /// Its path in the frame.
    fn frame_path(&self) -> Vec<Point> {
        // It is rounded, so that a section that only moved keeps its shape.
        let round = |v: f64| (v * 1e9).round() / 1e9;
        self.path()
            .into_iter()
            .map(|p| self.in_frame(p).map(round))
            .collect()
    }

    /// The line and its arrows, in the frame, and what is filled.
    pub(crate) fn drawing(&self) -> (Vec<Line>, Vec<Line>, Vec<crate::section_style::BlockMark>) {
        let path = self.frame_path();
        let side = self.side();
        let mut lines: Vec<Line> = vec![path.iter().map(|p| [p[0], p[1], 0.0]).collect()];
        let (mut fills, mut blocks) = (Vec::new(), Vec::new());
        let ends = [path[0], path[path.len() - 1]];
        for (n, p) in ends.into_iter().enumerate() {
            let mark = end_mark(&self.style, p, side);
            lines.extend(mark.lines);
            fills.extend(mark.fills);
            if let Some(mut block) = mark.block {
                // The block at the end is the mirror image of the one at the start.
                block.mirrored = block.mirrored && n == 1;
                blocks.push(block);
            }
        }
        (lines, fills, blocks)
    }

    /// The edge of what it sees, in the frame: the path, and the same path as far away as it sees.
    pub(crate) fn area(&self) -> Line {
        let far = self.side() * self.settings.depth / self.scale;
        let path = self.frame_path();
        let near = path.iter().map(|p| [p[0], p[1], 0.0]);
        let away = path.iter().rev().map(|p| [p[0], far, 0.0]);
        near.chain(away).collect()
    }

    /// Where the text at an end stands, in the frame, before it was moved.
    fn text_place(&self, end: End) -> [f64; 3] {
        let path = self.frame_path();
        let (p, n) = match end {
            End::Start => (path[0], 0),
            End::End => (path[path.len() - 1], 1),
        };
        let mark = end_mark(&self.style, p, self.side());
        let mut at = mark
            .text_at
            .unwrap_or_else(|| self.style.text_place(p, self.side()));
        let shift = self.text_shift[n];
        at[0] += shift[0];
        at[1] += shift[1];
        at
    }

    /// The texts at both ends.
    pub(crate) fn texts(&self) -> Vec<Text> {
        let way = self.direction();
        let turned = way[0] < -1e-6 || (way[0] < 1e-6 && way[1] < 0.0);
        let reference = self.settings.reference.trim();
        let text = |end: End, last: bool| Text {
            text: self.style.text(last, reference, &self.settings.name),
            at: self.text_place(end),
            height: self.style.text_height,
            turned,
        };
        let mut texts = vec![text(End::Start, false), text(End::End, true)];
        texts.retain(|t| !t.text.is_empty());
        texts
    }

    /// The same shape, wherever it stands.
    fn same_shape(&self, other: &Section) -> bool {
        self.scale == other.scale
            && self.drawing() == other.drawing()
            && self.texts() == other.texts()
            && self.area() == other.area()
            && self.style == other.style
    }

    /// Where a point of the frame is in the world.
    fn in_world(&self, p: Point) -> Point {
        let along = self.direction();
        let at = add(scale(along, p[0]), scale(left_of(along), p[1]));
        add(self.start, scale(at, self.scale))
    }

    fn handles(&self) -> SectionHandles {
        let at = |p: Point| [p[0], p[1], self.settings.elevation];
        let middle = scale(add(self.start, self.end), 0.5);
        let looks = self.looks();
        let world = |t: [f64; 3]| at(self.in_world([t[0], t[1]]));
        SectionHandles {
            start: at(self.start),
            end: at(self.end),
            depth: at(add(middle, scale(looks, self.settings.depth))),
            turn: at(add(
                self.start,
                scale(
                    looks,
                    (self.style.arrow_offset + self.style.arrow_size).max(0.1) * self.scale,
                ),
            )),
            jogs: self.jogs.iter().map(|p| at(*p)).collect(),
            start_text: world(self.text_place(End::Start)),
            end_text: world(self.text_place(End::End)),
        }
    }

    /// What limits the view, piece by piece. The cut of a piece is the upright plane along it, and
    /// its ends are square to it. How far it sees is measured from the first piece for all of them.
    /// A piece that runs in the viewing direction cuts nothing to see, so it has none.
    pub(crate) fn pieces(&self) -> Vec<[Limit; 4]> {
        let looks = self.looks();
        let far = add(self.start, scale(looks, self.settings.depth));
        let path = self.path();
        let limit = |point, keeps| Limit { point, keeps };
        let mut found = Vec::new();
        for ends in path.windows(2) {
            let Some(along) = unit(sub(ends[1], ends[0])) else {
                continue;
            };
            let mut normal = left_of(along);
            if dot(normal, looks) < 0.0 {
                normal = scale(normal, -1.0);
            }
            if dot(normal, looks) < 1e-6 {
                continue;
            }
            found.push([
                limit(ends[0], normal),
                limit(far, scale(looks, -1.0)),
                limit(ends[0], along),
                limit(ends[1], scale(along, -1.0)),
            ]);
        }
        found
    }

    /// What limits the view of its first piece.
    pub(crate) fn limits(&self) -> [Limit; 4] {
        self.pieces().first().copied().unwrap_or(
            [Limit {
                point: self.start,
                keeps: self.looks(),
            }; 4],
        )
    }

    /// What to save and draw, after it was `before`.
    pub(crate) fn changed(&self, before: Option<&Section>) -> ChangedSection {
        let (lines, fills, blocks) = self.drawing();
        ChangedSection {
            record: self.clone(),
            frame: self.frame(),
            shape_changed: !before.is_some_and(|b| b.same_shape(self)),
            scale: self.scale,
            lines,
            texts: self.texts(),
            fills,
            blocks,
            style: self.style.clone(),
            handles: self.handles(),
            looks: self.looks(),
            limits: self.limits(),
            pieces: self.pieces(),
        }
    }

    /// Add a point at the nearest place of the line.
    pub(crate) fn add_jog(&mut self, near: Point) -> Result<()> {
        let path = self.path();
        let nearest = path
            .windows(2)
            .enumerate()
            .map(|(i, p)| (i, closest(p[0], p[1], near)))
            .min_by(|a, b| distance(a.1, near).total_cmp(&distance(b.1, near)));
        let Some((at, point)) = nearest else {
            return Err(Error::new("The section line has no place for a jog."));
        };
        self.jogs.insert(at, point);
        self.check_path()
    }

    /// Take away the jog nearest to a point. The two ends stay.
    pub(crate) fn remove_jog(&mut self, near: Point) -> Result<()> {
        let nearest = self
            .jogs
            .iter()
            .enumerate()
            .min_by(|a, b| distance(*a.1, near).total_cmp(&distance(*b.1, near)));
        let Some((at, _)) = nearest else {
            return Err(Error::new(
                "This section line has no jog. Add one first: the two ends cannot be removed.",
            ));
        };
        self.jogs.remove(at);
        self.check_path()
    }

    /// Put a jog somewhere else.
    pub(crate) fn move_jog(&mut self, index: usize, to: Point) -> Result<()> {
        let jog = self
            .jogs
            .get_mut(index)
            .ok_or_else(|| Error::new("The section line has no such jog."))?;
        *jog = to;
        self.check_path()
    }

    /// Move the text at an end to a point of the world. It keeps its place beside that end.
    pub(crate) fn move_text(&mut self, end: End, to: Point) {
        let n = usize::from(end == End::End);
        self.text_shift[n] = [0.0, 0.0];
        let home = self.text_place(end);
        let wanted = self.in_frame(to);
        self.text_shift[n] = [wanted[0] - home[0], wanted[1] - home[1]];
    }
}

/// The nearest point to `near` on the piece from `a` to `b`.
fn closest(a: Point, b: Point, near: Point) -> Point {
    let piece = sub(b, a);
    let length = dot(piece, piece);
    if length == 0.0 {
        return a;
    }
    let t = (dot(sub(near, a), piece) / length).clamp(0.0, 1.0);
    add(a, scale(piece, t))
}

/// Whether two pieces cross each other or touch.
fn crosses(a: [Point; 2], b: [Point; 2]) -> bool {
    let turn = |p: Point, q: Point, r: Point| {
        let v = (q[0] - p[0]) * (r[1] - p[1]) - (q[1] - p[1]) * (r[0] - p[0]);
        if v.abs() < 1e-12 {
            0
        } else if v > 0.0 {
            1
        } else {
            -1
        }
    };
    let (d1, d2) = (turn(a[0], a[1], b[0]), turn(a[0], a[1], b[1]));
    let (d3, d4) = (turn(b[0], b[1], a[0]), turn(b[0], b[1], a[1]));
    if d1 != d2 && d3 != d4 {
        return true;
    }
    let on = |p: Point, q: Point, r: Point| {
        r[0] >= p[0].min(q[0])
            && r[0] <= p[0].max(q[0])
            && r[1] >= p[1].min(q[1])
            && r[1] <= p[1].max(q[1])
    };
    (d1 == 0 && on(a[0], a[1], b[0]))
        || (d2 == 0 && on(a[0], a[1], b[1]))
        || (d3 == 0 && on(b[0], b[1], a[0]))
        || (d4 == 0 && on(b[0], b[1], a[1]))
}
