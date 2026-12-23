#![allow(unused, non_snake_case)]
struct Item { Value: i32 }
fn item(value: i32) -> Box<Item> { Box::new(Item { Value: value }) }
struct Holder<T> { value: Option<T> }
impl<T> Holder<T> {
    fn Look(&self) -> &Option<T> { &self.value }
    fn Set(&mut self, value: T) { self.value = Some(value); }
    fn Clear(&mut self) { self.value = None; }
}
fn Run() -> i32 {
    let mut b = Box::new(Holder { value: Some(item(1)) });
    let i = b.Look();
    b.Clear();
    if i.is_none() { 0 } else { 1 }
}
fn main() { Run(); }
