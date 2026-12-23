#![allow(unused, non_snake_case)]
struct Item { Value: i32 }
fn item(value: i32) -> Box<Item> { Box::new(Item { Value: value }) }
struct Holder<T> { value: Option<T> }
impl<T> Holder<T> {
    fn Look(&self) -> &Option<T> { &self.value }
    fn Set(&mut self, value: T) { self.value = Some(value); }
    fn Clear(&mut self) { self.value = None; }
}
fn ClearAndMake(b: &mut Box<Holder<Box<Item>>>) -> Box<Item> { b.Clear(); item(2) }
fn main() { let mut b = Box::new(Holder { value: Some(item(1)) }); let r = &mut b; let v = ClearAndMake(&mut b); r.Set(v); }
