#![allow(unused, non_snake_case)]
struct Item { Kids: Box<[i32]> }
fn Shrink(kids: &mut Box<[i32]>) -> i32 { *kids = Box::new([7, 8]); 1 }
fn Run() -> i32 {
    let mut a: Box<[Option<Box<Item>>]> = Box::new([Some(Box::new(Item { Kids: Box::new([10, 20, 30]) }))]);
    // C# loads the array first, then evaluates the index.
    let kids = &a[0].as_ref().unwrap().Kids;
    return kids[Shrink(&mut a[0].as_mut().unwrap().Kids) as usize];
}
fn main() { std::process::exit(Run()); }
