#![allow(unused, non_snake_case)]
struct Item { Value: i32 }
fn item(value: i32) -> Box<Item> { Box::new(Item { Value: value }) }
struct Holder<T> { value: T }
impl<T> Holder<T> { fn Look(&self) -> &T { &self.value } }
fn Drop(item: Box<Item>) { }
fn main() { let b = Box::new(Holder { value: item(1) }); Drop(*b.Look()); }
