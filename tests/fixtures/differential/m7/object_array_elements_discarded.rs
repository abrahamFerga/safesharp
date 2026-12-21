#![allow(unused, non_snake_case)]
struct Item { Value: i32, Next: Option<Box<Item>> }
fn item(value: i32) -> Option<Box<Item>> { Some(Box::new(Item { Value: value, Next: None })) }
struct Shelf { _items: Box<[Option<Box<Item>>]> }
impl Shelf { fn At(&self, i: i32) -> &Option<Box<Item>> { &self._items[i as usize] } }
fn Front(a: &mut Box<[Option<Box<Item>>]>) -> &Option<Box<Item>> { &a[0] }
fn Run() -> i32 {
    let mut a: Box<[Option<Box<Item>>]> = Box::new([item(1), None]);
    a[0].as_mut().unwrap().Next = item(2);
    let _ = a[0];
    let _ = a[1];
    let _ = a[0].as_ref().unwrap().Next;
    Front(&mut a);
    let _ = Front(&mut a);
    let s = Shelf { _items: Box::new([item(4), None]) };
    s.At(1);
    let _ = s.At(0);
    let x = Box::new(Item { Value: 3, Next: None });
    let _ = x;
    let _ = x.Next;
    println!("{}", a[0].as_ref().unwrap().Next.as_ref().unwrap().Value + x.Value);
    return a[0].as_ref().unwrap().Value + s.At(0).as_ref().unwrap().Value;
}
fn main() { std::process::exit(Run()); }
