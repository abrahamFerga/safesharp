#![allow(unused, non_snake_case)]
struct Node { Value: i32 }
struct Good { Value: Option<Box<Node>>, Count: i32 }
enum Outcome { Good(Good), Bad(i32), Node(Box<Node>) }
impl Outcome { fn Look(&self) -> i32 { match self { Outcome::Good(g) => g.Count, Outcome::Bad(b) => *b, Outcome::Node(n) => n.Value } } }
fn UseNode(node: Option<Box<Node>>) -> i32 { node.map_or(0, |n| n.Value) }
fn Narrow(outcome: Outcome) -> i32 {
    if let Outcome::Good(good) = &outcome { if good.Count > 3 { return good.Value.as_ref().unwrap().Value * 100; } }
    outcome.Look()
}
fn TakeInside(outcome: Outcome) -> i32 {
    if let Outcome::Good(good) = &outcome { if good.Count > 3 { if let Outcome::Good(taken) = outcome { return UseNode(taken.Value) * 1000; } return 0; } }
    outcome.Look()
}
fn Not(outcome: Outcome) -> i32 { let Outcome::Node(node) = outcome else { return -outcome.Look(); }; UseNode(Some(node)) }
fn Both(a: Outcome, b: Outcome) -> i32 {
    if let (Outcome::Good(mut good), Outcome::Node(node)) = (a, b) { good.Value.as_mut().unwrap().Value += node.Value; return UseNode(Some(node)) + UseNode(good.Value) * 100; }
    0
}
fn BothLent(a: &mut Outcome, b: &mut Outcome) -> i32 {
    if let Outcome::Good(good) = a { if let Outcome::Node(node) = b { node.Value += good.Count; } }
    a.Look() * 100 + b.Look()
}
fn ElseIf(outcome: Outcome) -> i32 {
    if let Outcome::Bad(bad) = outcome { return bad; }
    else if let Outcome::Node(node) = outcome { return UseNode(Some(node)) * 10; }
    else if let Outcome::Good(good) = outcome { return UseNode(good.Value) * 100; }
    -1
}
fn Make(kind: i32, value: i32) -> Outcome {
    let node = Box::new(Node { Value: value });
    if kind == 0 { return Outcome::Good(Good { Value: Some(node), Count: value }); }
    if kind == 1 { return Outcome::Bad(value); }
    Outcome::Node(node)
}
fn main() {
    for i in 0..9 {
        let k = i % 3;
        print!("{} {} {} {}\r\n", Narrow(Make(k, i)), TakeInside(Make(k, i)), Not(Make(k, i)), ElseIf(Make(k, i)));
        let (mut a, mut b) = (Make(0, i), Make(k, 2));
        print!("{} {}\r\n", Both(Make(0, i), Make(k, 1)), BothLent(&mut a, &mut b));
    }
}
