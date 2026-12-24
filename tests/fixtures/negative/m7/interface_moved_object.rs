#![allow(unused, non_snake_case)]
trait IShape { fn Area(&mut self) -> i32; }
fn Take<T>(shape: T) -> i32 { 1 }
fn Use<T: IShape>(mut shape: T) -> i32 { let n = Take(shape); n + shape.Area() }
fn main() {}
