#![allow(unused, non_snake_case)]
struct Item { Value: i32 }
fn item(value: i32) -> Box<Item> { Box::new(Item { Value: value }) }
struct Holder<T> { value: T }
impl<T> Holder<T> {
    fn new(value: T) -> Self { Holder { value } }
    fn Look(&self) -> &T { &self.value }
    fn LookMut(&mut self) -> &mut T { &mut self.value }
    fn Set(&mut self, value: T) { self.value = value; }
}
fn Run() -> i32 {
    let mut b = Box::new(Holder::new(item(1)));
    b.LookMut().Value += 10;
    println!("{}", b.Look().Value);
    b.Set(item(2));
    b.LookMut().Value *= 3;
    let i = b.Look();
    println!("{}", i.Value);
    *b.LookMut() = item(7);
    let mut maybe: Box<Holder<Option<Box<Item>>>> = Box::new(Holder::new(None));
    maybe.Set(Some(item(20)));
    let found = maybe.Look();
    if let Some(f) = found { println!("{}", f.Value); }
    maybe.Set(None);
    println!("{}", maybe.Look().is_none());
    b.Look().Value
}
fn main() { std::process::exit(Run()); }
