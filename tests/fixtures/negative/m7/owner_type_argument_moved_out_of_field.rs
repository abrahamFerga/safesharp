#![allow(unused, non_snake_case)]
struct Item { Value: i32 }
fn item(value: i32) -> Box<Item> { Box::new(Item { Value: value }) }
struct Holder<T> { value: T }
impl<T> Holder<T> { fn MoveTo(&mut self, mut other: Box<Holder<T>>) { other.value = self.value; } }
fn main() { Holder { value: 1 }.MoveTo(Box::new(Holder { value: 2 })); }
