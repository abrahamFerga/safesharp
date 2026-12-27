#![allow(unused, non_snake_case)]
#[derive(Debug)]
struct Cell { Number: i32, Next: Result<Box<Cell>, i32> }
const Count: i32 = 500;
fn main() {
    let mut list: Result<Box<Cell>, i32> = Err(-1);
    for i in 0..Count { list = Ok(Box::new(Cell { Number: i, Next: list })); }
    let mut sum = 0;
    for _ in 0..Count / 2 { let cell = list.unwrap(); sum += cell.Number; list = cell.Next; }
    println!("{} {}", sum, list.is_ok());
}
