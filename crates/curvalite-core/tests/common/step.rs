//! A written IFC file read back as text: its entities, and where the solids of an element are.

use std::collections::BTreeMap;

/// The entities of a file by their number: the class and the text of each argument.
pub struct Step(pub BTreeMap<u64, (String, Vec<String>)>);

/// Split at the commas that are not in a string or in brackets.
pub fn split(text: &str) -> Vec<String> {
    let (mut all, mut one, mut depth, mut quoted) = (Vec::new(), String::new(), 0, false);
    for c in text.chars() {
        match c {
            '\'' => quoted = !quoted,
            '(' if !quoted => depth += 1,
            ')' if !quoted => depth -= 1,
            ',' if !quoted && depth == 0 => {
                all.push(std::mem::take(&mut one));
                continue;
            }
            _ => {}
        }
        one.push(c);
    }
    all.push(one);
    all
}

/// Every `#n` outside strings.
pub fn refs(text: &str) -> Vec<u64> {
    let outside: String = text.split('\'').step_by(2).collect();
    outside
        .split('#')
        .skip(1)
        .map(|after| {
            let digits: String = after.chars().take_while(char::is_ascii_digit).collect();
            digits.parse().unwrap()
        })
        .collect()
}

pub fn number(text: &str) -> f64 {
    text.parse().unwrap_or_else(|_| panic!("no number: {text}"))
}

/// The items of a list such as `(a,b)`.
pub fn items(list: &str) -> Vec<String> {
    split(&list[1..list.len() - 1])
}

impl Step {
    pub fn read(text: &str) -> Step {
        let mut all = BTreeMap::new();
        for line in text.lines().filter(|l| l.starts_with('#')) {
            let (id, rest) = line.split_once('=').unwrap();
            let (class, args) = rest.split_once('(').unwrap();
            let args = args.strip_suffix(");").unwrap();
            let id: u64 = id[1..].parse().unwrap();
            let old = all.insert(id, (class.to_string(), split(args)));
            assert!(old.is_none(), "#{id} is used twice");
        }
        Step(all)
    }

    pub fn get(&self, reference: &str) -> (&str, &[String]) {
        let id = refs(reference)[0];
        let (class, args) = &self.0[&id];
        (class, args)
    }

    pub fn of<'a>(&'a self, class: &'a str) -> impl Iterator<Item = (u64, &'a [String])> + 'a {
        let all = self.0.iter().filter(move |(_, e)| e.0 == class);
        all.map(|(id, e)| (*id, e.1.as_slice()))
    }

    pub fn point(&self, reference: &str) -> [f64; 3] {
        let (_, args) = self.get(reference);
        let v: Vec<f64> = items(&args[0]).iter().map(|v| number(v)).collect();
        [v[0], v[1], v.get(2).copied().unwrap_or(0.0)]
    }

    /// The points of a curve of a profile, in the profile's own plane.
    pub fn curve(&self, reference: &str, out: &mut Vec<[f64; 2]>) {
        let (class, args) = self.get(reference);
        match class {
            "IFCINDEXEDPOLYCURVE" => {
                let (_, list) = self.get(&args[0]);
                for p in items(&list[0]) {
                    let v: Vec<f64> = items(&p).iter().map(|v| number(v)).collect();
                    out.push([v[0], v[1]]);
                }
            }
            "IFCPOLYLINE" => items(&args[0]).iter().for_each(|p| {
                let q = self.point(p);
                out.push([q[0], q[1]]);
            }),
            "IFCCOMPOSITECURVE" => items(&args[0])
                .iter()
                .for_each(|s| self.curve(&self.get(s).1[2], out)),
            "IFCBSPLINECURVEWITHKNOTS" | "IFCRATIONALBSPLINECURVEWITHKNOTS" => {
                items(&args[1]).iter().for_each(|p| {
                    let q = self.point(p);
                    out.push([q[0], q[1]]);
                })
            }
            other => panic!("a curve this test does not know: {other}"),
        }
    }

    /// Corner points of a solid, seen from its storey. A round one is taken at steps.
    pub fn solid(&self, reference: &str, out: &mut Vec<[f64; 3]>) {
        let (class, args) = self.get(reference);
        match class {
            "IFCBOOLEANRESULT" => {
                self.solid(&args[1], out);
                if args[0] == ".UNION." {
                    self.solid(&args[2], out);
                }
            }
            "IFCCSGSOLID" => self.solid(&args[0], out),
            "IFCEXTRUDEDAREASOLID" | "IFCREVOLVEDAREASOLID" => {
                let (_, place) = self.get(&args[1]);
                let origin = self.point(&place[0]);
                let (z, x) = (self.point(&place[1]), self.point(&place[2]));
                let y = cross(z, x);
                let to = |p: [f64; 3]| {
                    [0, 1, 2].map(|i| origin[i] + p[0] * x[i] + p[1] * y[i] + p[2] * z[i])
                };
                let mut flat = Vec::new();
                self.curve(&self.get(&args[0]).1[2], &mut flat);
                if class == "IFCEXTRUDEDAREASOLID" {
                    let (along, depth) = (self.point(&args[2]), number(&args[3]));
                    for [a, b] in flat {
                        out.push(to([a, b, 0.0]));
                        out.push(to([0, 1, 2].map(|i| [a, b, 0.0][i] + along[i] * depth)));
                    }
                } else {
                    let (_, axis) = self.get(&args[2]);
                    let (c, k) = (self.point(&axis[0]), self.point(&axis[1]));
                    let angle = number(&args[3]);
                    for step in 0..=32 {
                        let turned = angle * f64::from(step) / 32.0;
                        flat.iter().for_each(|[a, b]| {
                            out.push(to(turn([*a, *b, 0.0], c, k, turned)));
                        });
                    }
                }
            }
            other => panic!("a solid this test does not know: {other}"),
        }
    }

    /// The lowest and highest corners of an element with its parts, in the model.
    pub fn bounds(&self, element: u64) -> [[f64; 3]; 2] {
        let mut points = Vec::new();
        let (_, args) = &self.0[&element];
        if args[6] != "$" {
            let (_, shape) = self.get(&args[6]);
            for rep in items(&shape[2]) {
                let (_, rep) = self.get(&rep);
                if rep[1] == "'Body'" {
                    items(&rep[3])
                        .iter()
                        .for_each(|i| self.solid(i, &mut points));
                }
            }
        }
        // An opening hangs in its wall and not in a storey; the tests have it on the ground.
        let floor = if self.0[&element].0 == "IFCOPENINGELEMENT" {
            0.0
        } else {
            self.storey_of(element).1
        };
        let mut all = [[f64::INFINITY; 3], [f64::NEG_INFINITY; 3]];
        for mut p in points {
            p[2] += floor;
            for i in 0..3 {
                all[0][i] = all[0][i].min(p[i]);
                all[1][i] = all[1][i].max(p[i]);
            }
        }
        for part in self.parts(element) {
            let [low, high] = self.bounds_of_part(part, floor);
            for i in 0..3 {
                all[0][i] = all[0][i].min(low[i]);
                all[1][i] = all[1][i].max(high[i]);
            }
        }
        all
    }

    pub fn bounds_of_part(&self, part: u64, floor: f64) -> [[f64; 3]; 2] {
        let mut points = Vec::new();
        let (_, shape) = self.get(&self.0[&part].1[6]);
        for rep in items(&shape[2]) {
            let (_, rep) = self.get(&rep);
            items(&rep[3])
                .iter()
                .for_each(|i| self.solid(i, &mut points));
        }
        let mut all = [[f64::INFINITY; 3], [f64::NEG_INFINITY; 3]];
        for p in points {
            let p = [p[0], p[1], p[2] + floor];
            for i in 0..3 {
                all[0][i] = all[0][i].min(p[i]);
                all[1][i] = all[1][i].max(p[i]);
            }
        }
        all
    }

    pub fn parts(&self, of: u64) -> Vec<u64> {
        self.of("IFCRELAGGREGATES")
            .filter(|(_, a)| refs(&a[4]) == [of])
            .flat_map(|(_, a)| refs(&a[5]))
            .collect()
    }

    /// The storey that holds an element, and its elevation.
    pub fn storey_of(&self, element: u64) -> (u64, f64) {
        let holds: Vec<u64> = self
            .of("IFCRELCONTAINEDINSPATIALSTRUCTURE")
            .filter(|(_, a)| refs(&a[4]).contains(&element))
            .map(|(_, a)| refs(&a[5])[0])
            .collect();
        assert_eq!(holds.len(), 1, "#{element} hangs in {} places", holds.len());
        let (class, args) = &self.0[&holds[0]];
        assert_eq!(class, "IFCBUILDINGSTOREY");
        (holds[0], number(args.last().unwrap()))
    }
}

pub fn cross(a: [f64; 3], b: [f64; 3]) -> [f64; 3] {
    [0, 1, 2].map(|i| {
        let (j, k) = ((i + 1) % 3, (i + 2) % 3);
        a[j] * b[k] - a[k] * b[j]
    })
}

/// `p` turned about the line through `c` along `k` by an angle in radians.
pub fn turn(p: [f64; 3], c: [f64; 3], k: [f64; 3], angle: f64) -> [f64; 3] {
    let length = k.iter().map(|v| v * v).sum::<f64>().sqrt();
    let k = k.map(|v| v / length);
    let v = [0, 1, 2].map(|i| p[i] - c[i]);
    let across = cross(k, v);
    let along: f64 = (0..3).map(|i| k[i] * v[i]).sum();
    let (sin, cos) = angle.sin_cos();
    [0, 1, 2].map(|i| c[i] + v[i] * cos + across[i] * sin + k[i] * along * (1.0 - cos))
}
