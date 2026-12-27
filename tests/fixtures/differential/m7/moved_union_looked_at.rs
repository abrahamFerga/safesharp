#![allow(unused, non_snake_case)]
struct Node { X: i32, Next: Option<Box<Node>> }
struct Circle { Center: Option<Box<Node>>, Radius: i32 }
impl Circle { fn Size(&self) -> i32 { self.Radius * self.Center.as_ref().map_or(1, |n| n.X) } }
struct Square { Side: i32 }
enum Shape { Circle(Circle), Square(Square), Node(Box<Node>) }
impl Shape {
    fn IsCircle(&self) -> bool { matches!(self, Shape::Circle(_)) }
    fn Size(&self) -> i32 {
        match self {
            Shape::Circle(c) => c.Center.as_ref().map_or(c.Radius, |n| n.X * c.Radius),
            Shape::Square(s) => s.Side * s.Side,
            Shape::Node(n) => n.X,
        }
    }
}
fn Inspect(shape: &Shape) -> i32 {
    let mut result = if let Shape::Node(_) = shape { 1 } else { 0 };
    if let Shape::Circle(circle) = shape { if circle.Radius > 4 { if let Some(center) = &circle.Center { result += center.X * 10000; } } }
    result
}
fn main() {
    let shape = Shape::Circle(Circle { Center: Some(Box::new(Node { X: 3, Next: None })), Radius: 5 });
    print!("{} {}\r\n", Inspect(&shape), shape.Size());
    if let Shape::Circle(a) = &shape { if let Shape::Circle(b) = &shape { print!("{}\r\n", a.Radius + b.Size() * 100 + shape.Size() * 10000); } }
    let size = if let Shape::Node(n) = &shape { n.X } else { -1 };
    print!("{} {}\r\n", size, shape.IsCircle());
}
