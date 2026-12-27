#![allow(unused, non_snake_case)]
struct Node { Value: i32, Next: Option<Box<Node>> }
struct Good { Value: Option<Box<Node>>, Count: i32 }
struct Bad { Code: i32 }
enum Outcome { Good(Good), Bad(Bad), Node(Box<Node>) }
struct Holder { Field: Outcome }
fn boxed(value: i32) -> Box<Node> { Box::new(Node { Value: value, Next: None }) }
fn Make(value: i32) -> Outcome {
    if value % 3 == 0 { return Outcome::Good(Good { Value: Some(boxed(value)), Count: value }); }
    if value % 3 == 1 { return Outcome::Node(boxed(value)); }
    Outcome::Bad(Bad { Code: value })
}
fn MakeHolder(value: i32) -> Box<Holder> { Box::new(Holder { Field: Make(value) }) }
fn main() {
    for i in 3..6 {
        if let Outcome::Good(good) = Make(i) { print!("{}\r\n", good.Count); }
        else if let Outcome::Node(node) = Make(i) { print!("{}\r\n", node.Value); }
    }
    let mut kept = None;
    if let Outcome::Node(mut first) = Make(4) { first.Next = Some(boxed(40)); kept = Some(first); }
    let mut kept = kept.unwrap();
    if let Outcome::Good(mut changed) = Make(6) { changed.Count += 1; kept.Next = changed.Value; changed.Value = None; print!("{}\r\n", changed.Count); }
    if let Outcome::Node(mut held) = MakeHolder(7).Field { held.Value += 1; print!("{}\r\n", held.Value); }
    for i in 0..2 {
        let a = Outcome::Node(boxed(20));
        let b = Make(21);
        if let Outcome::Node(chosen) = (if i == 0 { a } else { b }) { print!("{}\r\n", chosen.Value); }
    }
}
