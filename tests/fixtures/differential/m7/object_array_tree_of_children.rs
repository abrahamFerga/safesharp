#![allow(unused, non_snake_case)]
struct Tree { Value: i32, Children: Box<[Option<Box<Tree>>]> }
fn Build(depth: i32, value: i32) -> Box<Tree> {
    let width = if depth > 0 { 2 } else { 0 };
    let mut t = Box::new(Tree { Value: value, Children: (0..width).map(|_| None).collect() });
    if depth > 0 {
        t.Children[0] = Some(Build(depth - 1, value * 2));
        t.Children[1] = Some(Build(depth - 1, value * 2 + 1));
    }
    t
}
fn Sum(t: &Tree) -> i32 {
    let mut s = t.Value;
    for child in t.Children.iter() {
        if let Some(child) = child {
            s += Sum(child);
        }
    }
    s
}
fn Run() -> i32 {
    let t = Build(3, 1);
    return Sum(&t);
}
fn main() { std::process::exit(Run()); }
