#![allow(unused, non_snake_case)]
struct Node { Value: i32, Next: Option<Box<Node>> }
struct Circle { Center: Option<Box<Node>>, Radius: i32 }
impl Circle {
    fn Size(&self) -> i32 { self.Radius + self.Center.as_ref().map_or(0, |n| n.Value) }
    fn Grow(&mut self) { self.Radius += 1; }
    fn Clear(&mut self) { self.Center = None; }
    fn GrowTwice(&mut self) { self.Grow(); self.Grow(); }
}
struct Square { Side: i32 }
enum Shape { Circle(Circle), Square(Square), Node(Box<Node>) }
impl Shape {
    fn Size(&self) -> i32 { match self { Shape::Circle(c) => c.Size(), Shape::Square(s) => s.Side, Shape::Node(n) => n.Value } }
    fn Clear(&mut self) { *self = square(0); }
    fn Raise(&mut self) { if let Shape::Node(n) = self { n.Value += 1; } }
}
struct Holder { Shape: Shape }
impl Holder { fn Clear(&mut self) -> i32 { self.Shape = square(0); 1 } }
fn boxed(value: i32) -> Box<Node> { Box::new(Node { Value: value, Next: None }) }
fn node(value: i32) -> Shape { Shape::Node(boxed(value)) }
fn circle(value: i32) -> Circle { Circle { Center: Some(boxed(value)), Radius: value } }
fn square(side: i32) -> Shape { Shape::Square(Square { Side: side }) }
fn holder(shape: Shape) -> Box<Holder> { Box::new(Holder { Shape: shape }) }
fn Use(shape: Shape) -> i32 { shape.Size() }
fn UseNode(node: Option<Box<Node>>) -> i32 { node.map_or(0, |n| n.Value) }
fn Clear(shape: &mut Shape) -> i32 { *shape = square(0); 100 }
fn Two(a: i32, b: i32) -> i32 { a * 10 + b }
fn main() {
    let mut shape = Shape::Circle(circle(1));
    for i in 0..2 {
        let Shape::Circle(c) = &shape else { shape = square(1); continue; };
        let radius = c.Radius;
        if radius > 3 { std::process::exit(radius); }
    }
    std::process::exit(shape.Size());
}
