#![allow(unused, non_snake_case)]
struct Node { Value: i32 }
#[derive(Default)]
struct Inner { Node: Option<Box<Node>>, Number: i32 }
#[derive(Default, Clone)]
struct Plain { A: i32, Text: Option<String> }
#[derive(Default)]
struct Middle { First: Inner, Plain: Plain, Second: Inner }
#[derive(Default)]
struct Outer { Depth: i32, Middle: Middle, Last: Inner }
fn inner(value: i32) -> Inner { Inner { Node: Some(Box::new(Node { Value: value })), Number: value } }
impl Inner {
    fn Sum(&self) -> i32 { self.Node.as_ref().map_or(0, |n| n.Value) + self.Number }
    fn Add(&mut self, value: i32) { self.Number += value; if let Some(node) = &mut self.Node { node.Value += value; } }
}
impl Middle { fn Sum(&self) -> i32 { self.First.Sum() * 10 + self.Second.Sum() + self.Plain.A } }
impl Outer { fn Sum(&self) -> i32 { self.Middle.Sum() + self.Last.Sum() * 1000 + self.Depth } }
fn Make(start: i32) -> Outer {
    let mut outer = Outer { Depth: start, ..Default::default() };
    outer.Middle.First = inner(start + 1);
    outer.Middle.Second = inner(start + 2);
    outer.Last = inner(start + 3);
    outer
}
fn Second(middle: Middle) -> Inner { middle.Second }
fn Deep(mut outer: Outer) -> Inner { outer.Middle.First.Add(1); outer.Middle.First }
fn main() {
    let mut outer = Make(1);
    let mut plain = outer.Middle.Plain.clone();
    plain.A = 5;
    outer.Middle.Plain = plain;
    outer.Middle.First.Add(10);
    outer.Middle.Second.Node.as_mut().unwrap().Value = 50;
    let mut first = outer.Middle.First;
    first.Add(100);
    outer.Middle.First = outer.Middle.Second;
    outer.Middle.Second = first;
    print!("{}\r\n", outer.Sum());
    let middle = outer.Middle;
    print!("{} {} {}\r\n", outer.Depth, outer.Last.Sum(), middle.Sum());
    outer.Middle = middle;
    print!("{}\r\n", outer.Sum());
    print!("{}\r\n", Second(Make(2).Middle).Sum());
    print!("{}\r\n", Deep(Make(3)).Sum());
    print!("{}\r\n", Second(outer.Middle).Sum());
    print!("{}\r\n", outer.Last.Sum() + outer.Depth);
    outer = Make(4);
    outer.Middle = Middle::default();
    print!("{}\r\n", outer.Sum());
}
