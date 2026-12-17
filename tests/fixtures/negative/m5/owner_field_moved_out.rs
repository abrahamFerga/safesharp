#![allow(unused, non_snake_case)]
struct Leaf { Value: i32 }
struct Node { Leaf: Leaf }
fn Take(leaf: Leaf) -> i32 { leaf.Value }
fn main() {
    let mut node = Node { Leaf: Leaf { Value: 0 } };
    let r = &mut node;
    std::process::exit(Take(r.Leaf));
}
