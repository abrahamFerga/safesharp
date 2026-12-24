#![allow(unused, non_snake_case)]
trait IAdder<T> { fn Add(&mut self, other: &mut T) -> i32; }
fn Use<T: IAdder<T>>(shape: &mut T) -> i32 { shape.Add(shape) }
fn main() {}
