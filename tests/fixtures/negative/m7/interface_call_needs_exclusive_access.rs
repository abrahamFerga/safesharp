#![allow(unused, non_snake_case)]
trait IShape { fn Area(&mut self) -> i32; }
fn Area<T: IShape>(shape: &T) -> i32 { shape.Area() }
fn main() {}
