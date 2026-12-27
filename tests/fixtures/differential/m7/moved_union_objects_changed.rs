#![allow(unused, non_snake_case)]
struct Node { Value: i32, Next: Option<Box<Node>> }
struct Good { Value: Option<Box<Node>>, Numbers: Vec<i32> }
enum Outcome { Good(Good), Node(Box<Node>) }
impl Outcome {
    fn Look(&self) -> i32 {
        match self {
            Outcome::Good(g) => g.Value.as_ref().unwrap().Value * 100 + g.Numbers[0] * 10 + g.Numbers[1],
            Outcome::Node(n) => n.Value * 10 + n.Next.as_ref().map_or(0, |m| m.Value),
        }
    }
    fn Raise(&mut self) {
        if let Outcome::Good(good) = self { good.Value.as_mut().unwrap().Value += 1; }
        if let Outcome::Node(node) = self { node.Value += 1; }
    }
    fn Object(&self) -> Option<&Box<Node>> {
        if let Outcome::Good(good) = self { return good.Value.as_ref(); }
        if let Outcome::Node(node) = self { return Some(node); }
        None
    }
}
fn boxed(value: i32) -> Box<Node> { Box::new(Node { Value: value, Next: None }) }
fn Change(outcome: &mut Outcome, value: i32) {
    match outcome {
        Outcome::Good(good) => { good.Value.as_mut().unwrap().Value = value; good.Numbers[1] = value; }
        Outcome::Node(node) => { node.Value = value; node.Next = Some(boxed(value + 1)); }
    }
}
fn main() {
    let mut outcome = Outcome::Good(Good { Value: Some(boxed(1)), Numbers: vec![1, 2] });
    if let Outcome::Good(good) = &mut outcome { good.Value.as_mut().unwrap().Value = 5; good.Numbers[0] += 1; }
    print!("{}\r\n", outcome.Look());
    outcome.Raise();
    print!("{}\r\n", outcome.Object().unwrap().Value);
    Change(&mut outcome, 7);
    print!("{}\r\n", outcome.Look());
    outcome = Outcome::Node(boxed(3));
    Change(&mut outcome, 4);
    if let Outcome::Node(first) = &mut outcome { first.Next = None; first.Next = Some(boxed(9)); }
    print!("{}\r\n", outcome.Look());
}
