#![allow(unused, non_snake_case)]
struct Item { Value: i32, Next: Option<Box<Item>> }
impl Item { fn Peek(&self) -> i32 { let _ = self.Next; 1 } }
fn item(value: i32) -> Option<Box<Item>> { Some(Box::new(Item { Value: value, Next: None })) }
struct Shelf { _items: Box<[Option<Box<Item>>]> }
impl Shelf { fn At(&self, i: i32) -> &Option<Box<Item>> { &self._items[i as usize] } }
fn F(s: &Shelf) -> i32 { let _ = s.At(0).as_ref().unwrap().Next; 1 }
fn G(x: &Item) -> i32 { x.Peek() }
fn Run() -> i32 {
    let s = Shelf { _items: Box::new([item(4), None]) };
    let mut x = Box::new(Item { Value: 1, Next: None });
    x.Next = item(2);
    // In the order of C#: the object stays in its place while 'Peek' only reads.
    let loaded = x.Next.as_ref().unwrap();
    let sum = loaded.Value + x.Peek();
    x.Next.as_mut().unwrap().Value = sum;
    println!("{}", F(&s) + G(&x));
    let a: Box<[Option<Box<Item>>]> = Box::new([item(5), item(6)]);
    let c = x.Value == 1;
    let _ = if c { &a[0] } else { &a[1] };
    let _ = if c { &x } else { &x };
    let _ = if !c { &x.Next } else { &None };
    println!("{}", a[0].as_ref().unwrap().Value + a[1].as_ref().unwrap().Value + x.Value);
    return x.Next.as_ref().unwrap().Value;
}
fn main() { std::process::exit(Run()); }
